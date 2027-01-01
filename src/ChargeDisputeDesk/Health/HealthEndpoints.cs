using ChargeDisputeDesk.Data;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Health;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", CheckAsync).AllowAnonymous();
    }

    // Reads a real table, so it fails if the database is down or migrations were not applied.
    private static async Task<IResult> CheckAsync(
        AppDbContext db, ILogger<AppDbContext> logger, CancellationToken cancellationToken)
    {
        try
        {
            await db.Users.AnyAsync(cancellationToken);
            return Results.Ok(new { status = "ok", database = "ok" });
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Health check could not query the database");
            return Results.Problem(
                title: "Database unavailable",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
