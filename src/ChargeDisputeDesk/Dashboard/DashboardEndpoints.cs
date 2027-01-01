using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Data;
using ChargeDisputeDesk.Disputes;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Dashboard;

public record DashboardResponse(int OpenCount, decimal OpenTotalIls, int OverdueCount);

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", GetAsync).RequireAuthorization(AuthSetup.AgentOnly);
    }

    // One query, so the three figures always describe the same moment.
    private static async Task<IResult> GetAsync(AppDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var overdueBefore = clock.GetUtcNow() - Dispute.OverdueAfter;
        var figures = await db.Disputes
            .Where(d => d.Status != DisputeStatus.Approved && d.Status != DisputeStatus.Rejected)
            .GroupBy(_ => 1)
            .Select(open => new DashboardResponse(
                open.Count(),
                open.Sum(d => d.AmountIls),
                open.Count(d => d.SubmittedAt < overdueBefore)))
            .SingleOrDefaultAsync(cancellationToken);

        return Results.Ok(figures ?? new DashboardResponse(0, 0, 0));
    }
}
