using ChargeDisputeDesk.Disputes;

namespace ChargeDisputeDesk.Tests;

public class DisputeWorkflowTests
{
    private static readonly Guid FirstAgent = Guid.NewGuid();
    private static readonly Guid SecondAgent = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static Dispute InStatus(DisputeStatus status, decimal amount = 100m) => new()
    {
        Merchant = "Shop",
        Reason = "Reason",
        AmountIls = amount,
        Status = status,
        FirstApproverId = status == DisputeStatus.AwaitingSecondApproval ? FirstAgent : null
    };

    [Theory]
    [InlineData("0.01", DisputeStatus.Approved)]
    [InlineData("5000.00", DisputeStatus.Approved)]
    [InlineData("5000.01", DisputeStatus.AwaitingSecondApproval)]
    [InlineData("12400", DisputeStatus.AwaitingSecondApproval)]
    public void First_approval_depends_on_the_amount(string amount, DisputeStatus expected)
    {
        var dispute = InStatus(DisputeStatus.InReview, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(WorkflowResult.Ok, DisputeWorkflow.Approve(dispute, FirstAgent, Now));
        Assert.Equal(expected, dispute.Status);
    }

    [Fact]
    public void The_same_agent_cannot_give_both_approvals()
    {
        var dispute = InStatus(DisputeStatus.InReview, 5000.01m);
        DisputeWorkflow.Approve(dispute, FirstAgent, Now);

        Assert.Equal(WorkflowResult.SameAgentTwice, DisputeWorkflow.Approve(dispute, FirstAgent, Now));
        Assert.Equal(DisputeStatus.AwaitingSecondApproval, dispute.Status);
        Assert.Null(dispute.SecondApproverId);
        Assert.Single(dispute.StatusChanges);
    }

    [Fact]
    public void A_different_agent_completes_the_second_approval()
    {
        var dispute = InStatus(DisputeStatus.InReview, 5000.01m);
        DisputeWorkflow.Approve(dispute, FirstAgent, Now);

        Assert.Equal(WorkflowResult.Ok, DisputeWorkflow.Approve(dispute, SecondAgent, Now));
        Assert.Equal(DisputeStatus.Approved, dispute.Status);
        Assert.Equal(FirstAgent, dispute.FirstApproverId);
        Assert.Equal(SecondAgent, dispute.SecondApproverId);
    }

    [Theory]
    [InlineData(DisputeStatus.InReview)]
    [InlineData(DisputeStatus.AwaitingSecondApproval)]
    public void One_agent_can_reject_at_any_amount_but_must_give_a_reason(DisputeStatus from)
    {
        var dispute = InStatus(from, 12400m);

        Assert.Equal(WorkflowResult.ReasonRequired, DisputeWorkflow.Reject(dispute, FirstAgent, "  ", Now));
        Assert.Equal(from, dispute.Status);
        Assert.Equal(WorkflowResult.Ok, DisputeWorkflow.Reject(dispute, FirstAgent, "Valid charge", Now));
        Assert.Equal(DisputeStatus.Rejected, dispute.Status);
        Assert.Equal("Valid charge", dispute.RejectionReason);
    }

    // Every status and action combination that the allowed path does not contain.
    [Theory]
    [InlineData(DisputeStatus.New, "approve")]
    [InlineData(DisputeStatus.New, "reject")]
    [InlineData(DisputeStatus.InReview, "start")]
    [InlineData(DisputeStatus.AwaitingSecondApproval, "start")]
    [InlineData(DisputeStatus.Approved, "start")]
    [InlineData(DisputeStatus.Approved, "approve")]
    [InlineData(DisputeStatus.Approved, "reject")]
    [InlineData(DisputeStatus.Rejected, "start")]
    [InlineData(DisputeStatus.Rejected, "approve")]
    [InlineData(DisputeStatus.Rejected, "reject")]
    public void Everything_outside_the_allowed_path_is_refused(DisputeStatus from, string action)
    {
        var dispute = InStatus(from);
        var result = action switch
        {
            "start" => DisputeWorkflow.StartReview(dispute, SecondAgent, Now),
            "approve" => DisputeWorkflow.Approve(dispute, SecondAgent, Now),
            _ => DisputeWorkflow.Reject(dispute, SecondAgent, "Reason", Now)
        };

        Assert.Equal(WorkflowResult.NotAllowed, result);
        Assert.Equal(from, dispute.Status);
        Assert.Empty(dispute.StatusChanges);
    }

    [Fact]
    public void Each_change_records_who_when_and_both_statuses()
    {
        var dispute = InStatus(DisputeStatus.New);
        DisputeWorkflow.StartReview(dispute, FirstAgent, Now);

        var change = Assert.Single(dispute.StatusChanges);
        Assert.Equal(FirstAgent, change.ChangedById);
        Assert.Equal(Now, change.ChangedAt);
        Assert.Equal(DisputeStatus.New, change.OldStatus);
        Assert.Equal(DisputeStatus.InReview, change.NewStatus);
    }

    [Fact]
    public void Overdue_starts_after_seven_full_days_and_only_while_open()
    {
        var dispute = InStatus(DisputeStatus.New);
        dispute.SubmittedAt = Now.AddDays(-7);
        Assert.False(dispute.IsOverdue(Now));

        dispute.SubmittedAt = Now.AddDays(-7).AddSeconds(-1);
        Assert.True(dispute.IsOverdue(Now));

        dispute.Status = DisputeStatus.Approved;
        Assert.False(dispute.IsOverdue(Now));
    }
}
