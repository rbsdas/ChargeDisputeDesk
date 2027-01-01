using System.Net;
using System.Net.Http.Json;
using ChargeDisputeDesk.Data;
using ChargeDisputeDesk.Disputes;

namespace ChargeDisputeDesk.Tests;

[Collection("api")]
public class DisputeApiTests(ApiFixture api)
{
    private static object NewDispute(string merchant, decimal amount = 100m) =>
        new { merchant, chargeDate = "2026-12-01", amountIls = amount, reason = "Not my charge" };

    private static async Task<DisputeResponse> OpenAsync(HttpClient customer, string merchant, decimal amount = 100m)
    {
        var response = await customer.PostAsJsonAsync("/api/disputes", NewDispute(merchant, amount));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DisputeResponse>())!;
    }

    [Fact]
    public async Task Customers_see_only_their_own_disputes()
    {
        var first = await api.SignUpCustomerAsync();
        var second = await api.SignUpCustomerAsync();
        var mine = await OpenAsync(first, "First Shop");
        await OpenAsync(second, "Second Shop");

        var visible = await first.GetFromJsonAsync<List<DisputeResponse>>("/api/disputes/mine");
        Assert.Equal(mine.Id, Assert.Single(visible!).Id);
    }

    [Fact]
    public async Task Each_role_is_kept_out_of_the_other_roles_endpoints()
    {
        var customer = await api.SignUpCustomerAsync();
        var agent = await api.LogInSeededAsync(Seeder.FirstAgentEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/disputes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/api/disputes", NewDispute("Shop"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/disputes")).StatusCode);
    }

    [Theory]
    [InlineData("", "2026-12-01", 10.0)]
    [InlineData("Shop", "2999-01-01", 10.0)]
    [InlineData("Shop", "2026-12-01", 0.0)]
    [InlineData("Shop", "2026-12-01", -5.0)]
    [InlineData("Shop", "2026-12-01", 10.001)]
    public async Task Invalid_disputes_are_refused(string merchant, string chargeDate, double amountIls)
    {
        var customer = await api.SignUpCustomerAsync();
        var response = await customer.PostAsJsonAsync("/api/disputes", new { merchant, chargeDate, amountIls, reason = "Reason" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Agents_can_filter_by_status_and_search_by_merchant_or_customer()
    {
        var unique = Guid.NewGuid().ToString("N")[..10];
        var customer = await api.SignUpCustomerAsync($"Customer {unique}");
        var dispute = await OpenAsync(customer, $"100%_{unique}");
        var agent = await api.LogInSeededAsync(Seeder.FirstAgentEmail);

        async Task<List<DisputeResponse>> Find(string query) =>
            (await agent.GetFromJsonAsync<List<DisputeResponse>>($"/api/disputes?{query}"))!;

        Assert.Equal(dispute.Id, Assert.Single(await Find($"search=CUSTOMER {unique}")).Id);
        Assert.Equal(dispute.Id, Assert.Single(await Find($"search={Uri.EscapeDataString($"100%_{unique}")}")).Id);
        Assert.Empty(await Find($"search={unique}&status=Approved"));
        Assert.Empty(await Find($"search={Uri.EscapeDataString($"Customer_{unique}")}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await agent.GetAsync("/api/disputes?status=Nope")).StatusCode);
    }

    [Fact]
    public async Task Seed_data_matches_the_brief()
    {
        var agent = await api.LogInSeededAsync(Seeder.FirstAgentEmail);
        var seeded = (await agent.GetFromJsonAsync<List<DisputeResponse>>("/api/disputes"))!
            .Where(d => d.CustomerEmail is Seeder.FirstCustomerEmail or Seeder.SecondCustomerEmail).ToList();

        Assert.True(seeded.Count >= 8);
        Assert.Equal(2, seeded.Select(d => d.CustomerEmail).Distinct().Count());
        Assert.Contains(seeded, d => d.AmountIls == 5000m);
        Assert.Contains(seeded, d => d.AmountIls > 5000m);
        Assert.Equal(2, seeded.Count(d => d.IsOverdue));
    }
}
