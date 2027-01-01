using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Dashboard;
using ChargeDisputeDesk.Data;
using ChargeDisputeDesk.Disputes;
using ChargeDisputeDesk.Health;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// The cloud host chooses the port and provides it in PORT.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'Default' is not configured.");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddProblemDetails();
builder.Services.AddCookieAuth();
builder.Services.AddScoped<Seeder>();
builder.Services.AddSingleton(TimeProvider.System);

// A malformed request body is a 400 in every environment.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

// HTTPS ends at the host's proxy. Without this the app would believe every request is plain HTTP.
// The proxy's address is not fixed, so the default "loopback only" lists are cleared.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// Safe while there is a single instance: migrations and seed data are applied before requests are accepted.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<Seeder>().SeedAsync();
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

// The front end is public, so it is served before the sign-in checks. The data behind it is not.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapDisputeEndpoints();
app.MapDashboardEndpoints();

app.Run();
