using System.Security.Claims;
using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Data;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Disputes;

public record OpenDisputeRequest(string? Merchant, DateOnly? ChargeDate, decimal? AmountIls, string? Reason);

public record DisputeResponse(
    Guid Id, string Merchant, DateOnly ChargeDate, decimal AmountIls, string Reason, string Status,
    DateTimeOffset SubmittedAt, bool IsOverdue, string? RejectionReason, string CustomerName, string CustomerEmail);

// History is null for customers.
public record DisputeDetailResponse(
    DisputeResponse Dispute, uint Version, bool FirstApproverIsMe, List<StatusChangeResponse>? History);

public record StatusChangeResponse(string ChangedBy, DateTimeOffset ChangedAt, string OldStatus, string NewStatus);

// Version is the one the agent was looking at when they clicked.
public record ActionRequest(uint? Version);
public record RejectRequest(uint? Version, string? Reason);

public static class DisputeEndpoints
{
    private const decimal MaxAmountIls = 1_000_000m;
    private static readonly TimeZoneInfo Israel = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");

    public static void MapDisputeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/disputes");
        group.MapPost("/", OpenAsync).RequireAuthorization(AuthSetup.CustomerOnly);
        group.MapGet("/mine", ListMineAsync).RequireAuthorization(AuthSetup.CustomerOnly);
        group.MapGet("/", ListAllAsync).RequireAuthorization(AuthSetup.AgentOnly);
        group.MapGet("/{id:guid}", GetAsync).RequireAuthorization(); // owner or agent, checked inside

        group.MapPost("/{id:guid}/start-review", StartReviewAsync).RequireAuthorization(AuthSetup.AgentOnly);
        group.MapPost("/{id:guid}/approve", ApproveAsync).RequireAuthorization(AuthSetup.AgentOnly);
        group.MapPost("/{id:guid}/reject", RejectAsync).RequireAuthorization(AuthSetup.AgentOnly);
    }

    private static async Task<IResult> GetAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var dispute = await db.Disputes.AsNoTracking()
            .Include(d => d.Customer)
            .Include(d => d.StatusChanges).ThenInclude(c => c.ChangedBy)
            .SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

        var userId = principal.GetUserId();
        var isAgent = principal.IsInRole(nameof(UserRole.Agent));

        // 404 rather than 403, so a customer cannot learn that someone else's dispute exists.
        if (dispute is null || (!isAgent && dispute.CustomerId != userId))
        {
            return Results.Problem(title: "Dispute not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var summary = ToResponse(dispute, clock.GetUtcNow());
        if (!isAgent)
        {
            return Results.Ok(new DisputeDetailResponse(summary, dispute.Version, false, null));
        }

        var history = dispute.StatusChanges
            .OrderBy(c => c.ChangedAt).ThenBy(c => c.Id)
            .Select(c => new StatusChangeResponse(
                c.ChangedBy.FullName, c.ChangedAt, c.OldStatus.ToString(), c.NewStatus.ToString()))
            .ToList();
        return Results.Ok(new DisputeDetailResponse(summary, dispute.Version, dispute.FirstApproverId == userId, history));
    }

    private static Task<IResult> StartReviewAsync(
        Guid id, ActionRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider clock,
        CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, db,
            dispute => DisputeWorkflow.StartReview(dispute, principal.GetUserId(), clock.GetUtcNow()), cancellationToken);

    private static Task<IResult> ApproveAsync(
        Guid id, ActionRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider clock,
        CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, db,
            dispute => DisputeWorkflow.Approve(dispute, principal.GetUserId(), clock.GetUtcNow()), cancellationToken);

    private static async Task<IResult> RejectAsync(
        Guid id, RejectRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (request.Reason?.Length > 2000)
        {
            return Results.Problem(title: "The reason can be up to 2,000 characters.", statusCode: StatusCodes.Status400BadRequest);
        }
        return await ChangeAsync(id, request.Version, db,
            dispute => DisputeWorkflow.Reject(dispute, principal.GetUserId(), request.Reason, clock.GetUtcNow()), cancellationToken);
    }

    // Loads the dispute, checks the caller saw its latest version, applies the workflow and saves.
    private static async Task<IResult> ChangeAsync(
        Guid id, uint? version, AppDbContext db, Func<Dispute, WorkflowResult> change, CancellationToken cancellationToken)
    {
        if (version is null)
        {
            return Results.Problem(title: "The dispute version is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var dispute = await db.Disputes.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (dispute is null)
        {
            return Results.Problem(title: "Dispute not found.", statusCode: StatusCodes.Status404NotFound);
        }

        // Catches an agent acting on an old screen.
        if (dispute.Version != version)
        {
            return StaleVersion();
        }

        switch (change(dispute))
        {
            case WorkflowResult.NotAllowed:
                return Results.Problem(title: "This action is not allowed in the current status.", statusCode: StatusCodes.Status409Conflict);
            case WorkflowResult.SameAgentTwice:
                return Results.Problem(title: "The second approval must come from a different agent.", statusCode: StatusCodes.Status403Forbidden);
            case WorkflowResult.ReasonRequired:
                return Results.Problem(title: "A rejection needs a written reason.", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Catches two requests that both passed the check above at the same moment.
            return StaleVersion();
        }
        return Results.Ok(new { status = dispute.Status.ToString() });
    }

    private static IResult StaleVersion() => Results.Problem(
        title: "Another agent changed this dispute. Review the latest version and try again.",
        statusCode: StatusCodes.Status409Conflict);

    private static async Task<IResult> OpenAsync(
        OpenDisputeRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var todayInIsrael = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Israel).DateTime);
        var merchant = request.Merchant?.Trim() ?? "";
        var reason = request.Reason?.Trim() ?? "";

        var errors = new Dictionary<string, string[]>();
        if (merchant.Length is 0 or > 200)
        {
            errors["merchant"] = ["Enter the merchant, up to 200 characters."];
        }
        if (request.ChargeDate is null || request.ChargeDate > todayInIsrael)
        {
            errors["chargeDate"] = ["Enter a charge date that is not in the future."];
        }
        if (request.AmountIls is not (> 0 and <= MaxAmountIls) || decimal.Round(request.AmountIls.Value, 2) != request.AmountIls)
        {
            errors["amountIls"] = ["Enter an amount above 0 and up to 1,000,000, with at most 2 decimals."];
        }
        if (reason.Length is 0 or > 2000)
        {
            errors["reason"] = ["Enter a reason, up to 2,000 characters."];
        }
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var customerId = principal.GetUserId();
        var dispute = new Dispute
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Customer = await db.Users.SingleAsync(u => u.Id == customerId, cancellationToken),
            Merchant = merchant,
            ChargeDate = request.ChargeDate!.Value,
            AmountIls = request.AmountIls!.Value,
            Reason = reason,
            SubmittedAt = now
        };
        db.Disputes.Add(dispute);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/disputes/{dispute.Id}", ToResponse(dispute, now));
    }

    private static async Task<IResult> ListMineAsync(
        ClaimsPrincipal principal, AppDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var customerId = principal.GetUserId();
        var disputes = await db.Disputes.AsNoTracking()
            .Include(d => d.Customer)
            .Where(d => d.CustomerId == customerId)
            .OrderByDescending(d => d.SubmittedAt)
            .ToListAsync(cancellationToken);

        var now = clock.GetUtcNow();
        return Results.Ok(disputes.Select(d => ToResponse(d, now)));
    }

    private static async Task<IResult> ListAllAsync(
        string? status, string? search, AppDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        IQueryable<Dispute> query = db.Disputes.AsNoTracking().Include(d => d.Customer);

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<DisputeStatus>(status, ignoreCase: true, out var wanted) || !Enum.IsDefined(wanted))
            {
                return Results.Problem(title: "Unknown status.", statusCode: StatusCodes.Status400BadRequest);
            }
            query = query.Where(d => d.Status == wanted);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Escape the LIKE wildcards so that "50%" searches for exactly that text.
            var text = search.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            var pattern = $"%{text}%";
            query = query.Where(d =>
                EF.Functions.ILike(d.Merchant, pattern, @"\") ||
                EF.Functions.ILike(d.Customer.FullName, pattern, @"\") ||
                EF.Functions.ILike(d.Customer.Email, pattern, @"\"));
        }

        var disputes = await query.OrderBy(d => d.SubmittedAt).ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return Results.Ok(disputes.Select(d => ToResponse(d, now)));
    }

    private static DisputeResponse ToResponse(Dispute d, DateTimeOffset now) => new(
        d.Id, d.Merchant, d.ChargeDate, d.AmountIls, d.Reason, d.Status.ToString(), d.SubmittedAt,
        d.IsOverdue(now), d.RejectionReason, d.Customer.FullName, d.Customer.Email);
}
