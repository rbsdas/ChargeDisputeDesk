using System.Security.Claims;
using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Data;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Disputes;

public record OpenDisputeRequest(string? Merchant, DateOnly? ChargeDate, decimal? AmountIls, string? Reason);

public record DisputeResponse(
    Guid Id, string Merchant, DateOnly ChargeDate, decimal AmountIls, string Reason, string Status,
    DateTimeOffset SubmittedAt, bool IsOverdue, string? RejectionReason, string CustomerName, string CustomerEmail);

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
    }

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
