using System.Net;
using System.Net.Http.Json;
using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Data;

namespace ChargeDisputeDesk.Tests;

[Collection("api")]
public class AuthTests(ApiFixture api)
{
    [Fact]
    public async Task Sign_up_always_creates_a_customer_even_if_a_role_is_sent()
    {
        var client = api.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/signup", new
        {
            fullName = "Mallory",
            email = $"{Guid.NewGuid():N}@example.com",
            password = Guid.NewGuid().ToString("N"),
            role = "Agent"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me");
        Assert.Equal("Customer", me!.Role);
    }

    [Theory]
    [InlineData(Seeder.FirstAgentEmail)]
    [InlineData(Seeder.SecondAgentEmail)]
    public async Task Seeded_agents_can_log_in(string email)
    {
        var client = await api.LogInSeededAsync(email);
        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me");
        Assert.Equal("Agent", me!.Role);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_are_refused()
    {
        var client = api.CreateClient();
        foreach (var email in new[] { Seeder.FirstAgentEmail, "nobody@example.com" })
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "not-the-password" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task An_email_can_only_be_registered_once_ignoring_case()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var password = Guid.NewGuid().ToString("N");
        var first = await api.CreateClient().PostAsJsonAsync("/api/auth/signup", new { fullName = "A", email, password });
        var second = await api.CreateClient().PostAsJsonAsync("/api/auth/signup",
            new { fullName = "B", email = email.ToUpperInvariant(), password });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Invalid_sign_up_is_refused()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/signup",
            new { fullName = " ", email = "not-an-email", password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Signed_out_users_get_401_and_logging_out_ends_the_session()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/auth/me")).StatusCode);

        var client = await api.SignUpCustomerAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
