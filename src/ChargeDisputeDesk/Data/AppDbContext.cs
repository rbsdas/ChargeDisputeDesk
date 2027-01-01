using ChargeDisputeDesk.Accounts;
using ChargeDisputeDesk.Disputes;
using Microsoft.EntityFrameworkCore;

namespace ChargeDisputeDesk.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Dispute> Disputes => Set<Dispute>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Email).HasMaxLength(254);
            user.Property(u => u.FullName).HasMaxLength(100);
            user.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            user.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<Dispute>(dispute =>
        {
            dispute.Property(d => d.Merchant).HasMaxLength(200);
            dispute.Property(d => d.AmountIls).HasPrecision(12, 2);
            dispute.Property(d => d.Reason).HasMaxLength(2000);
            dispute.Property(d => d.RejectionReason).HasMaxLength(2000);
            dispute.Property(d => d.Status).HasConversion<string>().HasMaxLength(30);
            dispute.Property(d => d.Version).IsRowVersion();
            dispute.HasIndex(d => d.Status);

            dispute.HasOne(d => d.Customer).WithMany().HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.Restrict);
            dispute.HasOne<User>().WithMany().HasForeignKey(d => d.FirstApproverId).OnDelete(DeleteBehavior.Restrict);
            dispute.HasOne<User>().WithMany().HasForeignKey(d => d.SecondApproverId).OnDelete(DeleteBehavior.Restrict);
            dispute.HasMany(d => d.StatusChanges).WithOne().HasForeignKey(c => c.DisputeId).OnDelete(DeleteBehavior.Restrict);

            // Second line of defence behind DisputeWorkflow.
            dispute.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Disputes_PositiveAmount", """ "AmountIls" > 0 """);
                table.HasCheckConstraint("CK_Disputes_TwoDifferentApprovers",
                    """ "SecondApproverId" IS NULL OR ("FirstApproverId" IS NOT NULL AND "SecondApproverId" <> "FirstApproverId") """);
                table.HasCheckConstraint("CK_Disputes_ApprovedHasApprovers",
                    """ "Status" <> 'Approved' OR ("FirstApproverId" IS NOT NULL AND ("AmountIls" <= 5000 OR "SecondApproverId" IS NOT NULL)) """);
                table.HasCheckConstraint("CK_Disputes_RejectedHasReason",
                    """ "Status" <> 'Rejected' OR "RejectionReason" IS NOT NULL """);
            });
        });

        modelBuilder.Entity<DisputeStatusChange>(change =>
        {
            change.Property(c => c.OldStatus).HasConversion<string>().HasMaxLength(30);
            change.Property(c => c.NewStatus).HasConversion<string>().HasMaxLength(30);
            change.HasOne(c => c.ChangedBy).WithMany().HasForeignKey(c => c.ChangedById).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
