using ChargeDisputeDesk.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Data;

// Demo data only. Passwords come from configuration (Seed:AgentPassword), never from source code.
public class Seeder(
    AppDbContext db, IPasswordHasher<User> hasher, IConfiguration configuration, ILogger<Seeder> logger)
{
    public const string FirstAgentEmail = "agent1@disputes.example";
    public const string SecondAgentEmail = "agent2@disputes.example";

    public async Task SeedAsync()
    {
        var agentPassword = configuration["Seed:AgentPassword"];
        if (string.IsNullOrEmpty(agentPassword))
        {
            logger.LogWarning("Seed:AgentPassword is not set, so no demo agents were created");
            return;
        }

        await AddUserIfMissingAsync(FirstAgentEmail, "Noa Levi", UserRole.Agent, agentPassword);
        await AddUserIfMissingAsync(SecondAgentEmail, "Amir Cohen", UserRole.Agent, agentPassword);
        await db.SaveChangesAsync();
    }

    private async Task AddUserIfMissingAsync(string email, string fullName, UserRole role, string password)
    {
        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            return;
        }

        var user = new User { Id = Guid.NewGuid(), Email = email, FullName = fullName, PasswordHash = "", Role = role };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
    }
}
