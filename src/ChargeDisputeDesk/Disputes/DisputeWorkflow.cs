namespace ChargeDisputeDesk.Disputes;

public enum WorkflowResult
{
    Ok,
    NotAllowed,
    SameAgentTwice,
    ReasonRequired
}

// The only place that changes a dispute's status. Anything not written here is refused.
public static class DisputeWorkflow
{
    public const decimal SingleApprovalLimitIls = 5000m;

    public static WorkflowResult StartReview(Dispute dispute, Guid agentId, DateTimeOffset now)
    {
        if (dispute.Status != DisputeStatus.New)
        {
            return WorkflowResult.NotAllowed;
        }

        ChangeStatus(dispute, DisputeStatus.InReview, agentId, now);
        return WorkflowResult.Ok;
    }

    // The caller only says "approve". The stored amount decides whether a second agent is needed.
    public static WorkflowResult Approve(Dispute dispute, Guid agentId, DateTimeOffset now)
    {
        switch (dispute.Status)
        {
            case DisputeStatus.InReview:
                dispute.FirstApproverId = agentId;
                var next = dispute.AmountIls > SingleApprovalLimitIls
                    ? DisputeStatus.AwaitingSecondApproval
                    : DisputeStatus.Approved;
                ChangeStatus(dispute, next, agentId, now);
                return WorkflowResult.Ok;

            case DisputeStatus.AwaitingSecondApproval when dispute.FirstApproverId == agentId:
                return WorkflowResult.SameAgentTwice;

            case DisputeStatus.AwaitingSecondApproval:
                dispute.SecondApproverId = agentId;
                ChangeStatus(dispute, DisputeStatus.Approved, agentId, now);
                return WorkflowResult.Ok;

            default:
                return WorkflowResult.NotAllowed;
        }
    }

    // One agent is enough at any amount, including the agent who gave the first approval.
    public static WorkflowResult Reject(Dispute dispute, Guid agentId, string? reason, DateTimeOffset now)
    {
        if (dispute.Status is not (DisputeStatus.InReview or DisputeStatus.AwaitingSecondApproval))
        {
            return WorkflowResult.NotAllowed;
        }
        if (string.IsNullOrWhiteSpace(reason))
        {
            return WorkflowResult.ReasonRequired;
        }

        dispute.RejectionReason = reason.Trim();
        ChangeStatus(dispute, DisputeStatus.Rejected, agentId, now);
        return WorkflowResult.Ok;
    }

    private static void ChangeStatus(Dispute dispute, DisputeStatus newStatus, Guid agentId, DateTimeOffset now)
    {
        dispute.StatusChanges.Add(new DisputeStatusChange
        {
            ChangedById = agentId,
            ChangedAt = now,
            OldStatus = dispute.Status,
            NewStatus = newStatus
        });
        dispute.Status = newStatus;
    }
}
