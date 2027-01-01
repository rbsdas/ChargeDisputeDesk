using System.Net;
using System.Net.Http.Json;
using ChargeDisputeDesk.Dashboard;
using ChargeDisputeDesk.Data;
using ChargeDisputeDesk.Disputes;

namespace ChargeDisputeDesk.Tests;

[Collection("api")]
public class StatusApiTests(ApiFixture api)
{
    private async Task<(HttpClient Customer, Guid Id)> OpenAsync(decimal amount)
    {
        var customer = await api.SignUpCustomerAsync();
        var response = await customer.PostAsJsonAsync("/api/disputes",
            new { merchant = "Shop", chargeDate = "2026-12-01", amountIls = amount, reason = "Not my charge" });
        response.EnsureSuccessStatusCode();
        return (customer, (await response.Content.ReadFromJsonAsync<DisputeResponse>())!.Id);
    }

    private static async Task<DisputeDetailResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<DisputeDetailResponse>($"/api/disputes/{id}"))!;

    private static async Task<HttpStatusCode> ActAsync(HttpClient client, Guid id, string action, uint version, string? reason = null) =>
        (await client.PostAsJsonAsync($"/api/disputes/{id}/{action}", new { version, reason })).StatusCode;

    private static async Task<HttpStatusCode> ActOnLatestAsync(HttpClient client, Guid id, string action, string? reason = null) =>
        await ActAsync(client, id, action, (await GetAsync(client, id)).Version, reason);

    [Fact]
    public async Task Above_5000_needs_two_different_agents()
    {
        var (_, id) = await OpenAsync(5000.01m);
        var noa = await api.LogInSeededAsync(Seeder.FirstAgentEmail);
        var amir = await api.LogInSeededAsync(Seeder.SecondAgentEmail);

        Assert.Equal(HttpStatusCode.OK, await ActOnLatestAsync(noa, id, "start-review"));
        Assert.Equal(HttpStatusCode.OK, await ActOnLatestAsync(noa, id, "approve"));
        Assert.Equal("AwaitingSecondApproval", (await GetAsync(noa, id)).Dispute.Status);

        Assert.Equal(HttpStatusCode.Forbidden, await ActOnLatestAsync(noa, id, "approve"));
        Assert.Equal(HttpStatusCode.OK, await ActOnLatestAsync(amir, id, "approve"));

        var detail = await GetAsync(noa, id);
        Assert.Equal("Approved", detail.Dispute.Status);
        Assert.Equal(["Noa Levi", "Noa Levi", "Amir Cohen"], detail.History!.Select(h => h.ChangedBy));
        Assert.Equal(["New", "InReview", "AwaitingSecondApproval"], detail.History!.Select(h => h.OldStatus));
        Assert.Equal(["InReview", "AwaitingSecondApproval", "Approved"], detail.History!.Select(h => h.NewStatus));
        Assert.Equal(HttpStatusCode.Conflict, await ActOnLatestAsync(amir, id, "reject", "Too late"));
    }

    [Fact]
    public async Task Exactly_5000_needs_one_agent()
    {
        var (_, id) = await OpenAsync(5000.00m);
        var noa = await api.LogInSeededAsync(Seeder.FirstAgentEmail);
        await ActOnLatestAsync(noa, id, "start-review");
        await ActOnLatestAsync(noa, id, "approve");
        Assert.Equal("Approved", (await GetAsync(noa, id)).Dispute.Status);
    }

    [Fact]
    public async Task An_old_screen_cannot_turn_into_a_second_approval()
    {
        var (_, id) = await OpenAsync(9000m);
        var noa = await api.LogInSeededAsync(Seeder.FirstAgentEmail);
        var amir = await api.LogInSeededAsync(Seeder.SecondAgentEmail);
        await ActOnLatestAsync(noa, id, "start-review");
        var seenByBoth = (await GetAsync(amir, id)).Version;

        var results = await Task.WhenAll(
            ActAsync(noa, id, "approve", seenByBoth), ActAsync(amir, id, "approve", seenByBoth));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Order());
        var detail = await GetAsync(noa, id);
        Assert.Equal("AwaitingSecondApproval", detail.Dispute.Status);
        Assert.Equal(2, detail.History!.Count);
    }

    [Fact]
    public async Task Rejecting_needs_a_reason_and_the_customer_sees_it_without_the_history()
    {
        var (customer, id) = await OpenAsync(100m);
        var noa = await api.LogInSeededAsync(Seeder.FirstAgentEmail);
        await ActOnLatestAsync(noa, id, "start-review");

        Assert.Equal(HttpStatusCode.BadRequest, await ActOnLatestAsync(noa, id, "reject", " "));
        Assert.Equal(HttpStatusCode.OK, await ActOnLatestAsync(noa, id, "reject", "Valid charge"));

        var seen = await GetAsync(customer, id);
        Assert.Equal("Valid charge", seen.Dispute.RejectionReason);
        Assert.Null(seen.History);
    }

    [Fact]
    public async Task Customers_cannot_change_a_status_or_open_another_customers_dispute()
    {
        var (owner, id) = await OpenAsync(100m);
        var stranger = await api.SignUpCustomerAsync();
        var version = (await GetAsync(owner, id)).Version;

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/disputes/{id}")).StatusCode);
        foreach (var action in new[] { "start-review", "approve", "reject" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await ActAsync(owner, id, action, version, "reason"));
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_matches_the_queue()
    {
        await OpenAsync(123.45m);
        var noa = await api.LogInSeededAsync(Seeder.FirstAgentEmail);
        var open = (await noa.GetFromJsonAsync<List<DisputeResponse>>("/api/disputes"))!
            .Where(d => d.Status is not ("Approved" or "Rejected")).ToList();

        var dashboard = await noa.GetFromJsonAsync<DashboardResponse>("/api/dashboard");

        Assert.Equal(new DashboardResponse(open.Count, open.Sum(d => d.AmountIls), open.Count(d => d.IsOverdue)), dashboard);
        Assert.Equal(2, dashboard!.OverdueCount);
    }
}
