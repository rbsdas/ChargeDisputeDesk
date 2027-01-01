using ChargeDisputeDesk.Accounts;

namespace ChargeDisputeDesk.Disputes;

public enum DisputeStatus
{
    New,
    InReview,
    AwaitingSecondApproval,
    Approved,
    Rejected
}

public class Dispute
{
    public static readonly TimeSpan OverdueAfter = TimeSpan.FromDays(7);

    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public User Customer { get; set; } = null!;
    public required string Merchant { get; set; }
    public DateOnly ChargeDate { get; set; }
    public decimal AmountIls { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }

    // Changed only by DisputeWorkflow.
    public DisputeStatus Status { get; set; } = DisputeStatus.New;
    public Guid? FirstApproverId { get; set; }
    public Guid? SecondApproverId { get; set; }
    public string? RejectionReason { get; set; }
    public List<DisputeStatusChange> StatusChanges { get; } = [];

    // Changes on every update, so two agents cannot act on the same version.
    public uint Version { get; set; }

    public bool IsOpen => Status is not (DisputeStatus.Approved or DisputeStatus.Rejected);

    public bool IsOverdue(DateTimeOffset now) => IsOpen && SubmittedAt < now - OverdueAfter;
}

public class DisputeStatusChange
{
    public long Id { get; set; }
    public Guid DisputeId { get; set; }
    public Guid ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public DateTimeOffset ChangedAt { get; set; }
    public DisputeStatus OldStatus { get; set; }
    public DisputeStatus NewStatus { get; set; }
}
