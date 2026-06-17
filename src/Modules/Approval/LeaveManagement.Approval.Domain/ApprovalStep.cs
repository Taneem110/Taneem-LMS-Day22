namespace LeaveManagement.Approval.Domain;

public class ApprovalStep
{
    public Guid Id { get; private set; }
    public Guid LeaveRequestId { get; private set; }
    public Guid ActorId { get; private set; }
    public ApprovalStepType StepType { get; private set; }
    public ApprovalDecision Decision { get; private set; }
    public string? Comment { get; private set; }
    public DateTime ActedAt { get; private set; }

    private ApprovalStep() { }

    public static ApprovalStep Record(Guid leaveRequestId, Guid actorId, ApprovalStepType stepType, ApprovalDecision decision, string? comment )
        => new()
        {
            Id = Guid.NewGuid(),
            LeaveRequestId = leaveRequestId,
            ActorId = actorId,
            StepType = stepType,
            Decision = decision,
            Comment = comment,
            ActedAt = DateTime.UtcNow
        };
}

public enum ApprovalStepType { Manager, HR }
public enum ApprovalDecision { Approved, Rejected }
