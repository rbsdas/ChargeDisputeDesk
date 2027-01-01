using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Disputes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Data;

// Invented demo data only. Passwords come from configuration (Seed:...), never from source code.
public class Seeder(
    AppDbContext db, IPasswordHasher<User> hasher, IConfiguration configuration, TimeProvider clock, ILogger<Seeder> logger)
{
    public const string FirstAgentEmail = "agent1@disputes.example";
    public const string SecondAgentEmail = "agent2@disputes.example";
    public const string FirstCustomerEmail = "dana@example.com";
    public const string SecondCustomerEmail = "yossi@example.com";

    public async Task SeedAsync()
    {
        var agentPassword = configuration["Seed:AgentPassword"];
        var customerPassword = configuration["Seed:CustomerPassword"];
        if (string.IsNullOrEmpty(agentPassword) || string.IsNullOrEmpty(customerPassword))
        {
            logger.LogWarning("Seed:AgentPassword or Seed:CustomerPassword is not set, so no demo data was created");
            return;
        }

        var noa = await GetOrAddUserAsync(FirstAgentEmail, "Noa Levi", UserRole.Agent, agentPassword);
        var amir = await GetOrAddUserAsync(SecondAgentEmail, "Amir Cohen", UserRole.Agent, agentPassword);
        var dana = await GetOrAddUserAsync(FirstCustomerEmail, "Dana Mizrahi", UserRole.Customer, customerPassword);
        var yossi = await GetOrAddUserAsync(SecondCustomerEmail, "Yossi Peretz", UserRole.Customer, customerPassword);

        if (!await db.Disputes.AnyAsync())
        {
            AddDisputes(noa.Id, amir.Id, dana.Id, yossi.Id);
        }
        await db.SaveChangesAsync();
    }

    // Seeded decisions go through DisputeWorkflow too, so their history is complete and valid.
    private void AddDisputes(Guid noa, Guid amir, Guid dana, Guid yossi)
    {
        var now = clock.GetUtcNow();

        Add(dana, "Galil Electronics", 5000.00m, "I returned the television and was not refunded.", now.AddDays(-1));
        Add(yossi, "Online Shoes", 5000.01m, "I do not recognise this charge.", now.AddHours(-12));
        Add(yossi, "TechMart", 1899.00m, "I was charged twice for one order.", now.AddDays(-4));
        Add(dana, "Cafe Tamar", 86.40m, "The amount is higher than my receipt.", now.AddDays(-10)); // overdue

        var streaming = Add(yossi, "StreamBox", 54.90m, "I cancelled this subscription last month.", now.AddDays(-9)); // overdue
        DisputeWorkflow.StartReview(streaming, noa, now.AddDays(-8));

        var flight = Add(dana, "Skyline Travel", 7250.50m, "The flight was cancelled and not refunded.", now.AddDays(-2));
        DisputeWorkflow.StartReview(flight, amir, now.AddDays(-1));

        var sofa = Add(yossi, "Carmel Furniture", 12400.00m, "The sofa was never delivered.", now.AddDays(-3));
        DisputeWorkflow.StartReview(sofa, noa, now.AddDays(-2));
        DisputeWorkflow.Approve(sofa, noa, now.AddDays(-1));

        var gym = Add(dana, "FitZone Gym", 249.00m, "I was charged after cancelling.", now.AddDays(-12));
        DisputeWorkflow.StartReview(gym, noa, now.AddDays(-11));
        DisputeWorkflow.Approve(gym, amir, now.AddDays(-10));

        var parking = Add(yossi, "Parking Central", 320.00m, "I think the parking rate was wrong.", now.AddDays(-6));
        DisputeWorkflow.StartReview(parking, amir, now.AddDays(-5));
        DisputeWorkflow.Reject(parking, amir, "The charge matches the posted rate and the exit time.", now.AddDays(-5));
    }

    private Dispute Add(Guid customerId, string merchant, decimal amount, string reason, DateTimeOffset submittedAt)
    {
        var dispute = new Dispute
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Merchant = merchant,
            AmountIls = amount,
            Reason = reason,
            SubmittedAt = submittedAt,
            ChargeDate = DateOnly.FromDateTime(submittedAt.UtcDateTime).AddDays(-3)
        };
        db.Disputes.Add(dispute);
        return dispute;
    }

    private async Task<User> GetOrAddUserAsync(string email, string fullName, UserRole role, string password)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
        if (user is null)
        {
            user = new User { Id = Guid.NewGuid(), Email = email, FullName = fullName, PasswordHash = "", Role = role };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }
        return user;
    }
}
