using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace ChargeDisputeDesk.Tests;

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFixture>;

// Runs the real application against a throwaway PostgreSQL container.
public class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();
    private readonly string _seedPassword = Guid.NewGuid().ToString("N");

    public WebApplicationFactory<Program> App { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        App = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
            host.UseSetting("Seed:AgentPassword", _seedPassword);
            host.UseSetting("Seed:CustomerPassword", _seedPassword);
        });
    }

    // https, because the sign-in cookie is only sent over HTTPS.
    public HttpClient CreateClient() =>
        App.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<HttpClient> LogInSeededAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = _seedPassword });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public async Task<HttpClient> SignUpCustomerAsync(string fullName = "Test Customer")
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/signup",
            new { fullName, email = $"{Guid.NewGuid():N}@example.com", password = Guid.NewGuid().ToString("N") });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public async Task DisposeAsync()
    {
        await App.DisposeAsync();
        await _database.DisposeAsync();
    }
}
