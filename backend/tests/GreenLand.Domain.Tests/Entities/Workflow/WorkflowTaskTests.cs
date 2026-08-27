using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Domain.Tests.Entities.Workflow;

public class WorkflowTaskTests
{
    private static WorkflowTask CreateAssigned(Guid? assignee = null) =>
        WorkflowTask.Create(
            Guid.NewGuid(), Guid.NewGuid(), "managerApproval", WorkflowTaskType.Approval,
            "Approve leave", "hr", "LeaveRequest", "entity-1",
            assignee ?? Guid.NewGuid(), WorkflowTaskPriority.Normal, null, null);

    [Fact]
    public void Complete_ApprovalWithoutDecision_Throws()
    {
        var task = CreateAssigned();

        Assert.Throws<InvalidOperationException>(() =>
            task.Complete(Guid.NewGuid(), null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_Twice_Throws()
    {
        var task = CreateAssigned();
        var actor = Guid.NewGuid();
        task.Complete(actor, WorkflowDecision.Approved, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            task.Complete(actor, WorkflowDecision.Approved, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_CompletedTask_Throws()
    {
        var task = CreateAssigned();
        task.Complete(Guid.NewGuid(), WorkflowDecision.Rejected, "not eligible", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => task.Cancel(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Claim_ByNonAssignee_Throws()
    {
        var task = CreateAssigned(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => task.Claim(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_RecordsDecisionActorAndComment()
    {
        var task = CreateAssigned();
        var actor = Guid.NewGuid();

        task.Complete(actor, WorkflowDecision.Approved, "Looks fine.", DateTimeOffset.UtcNow);

        Assert.Equal(WorkflowTaskStatus.Completed, task.Status);
        Assert.Equal(actor, task.CompletedBy);
        Assert.Equal(WorkflowDecision.Approved, task.Decision);
        Assert.Equal("Looks fine.", task.CompletionComment);
    }
}
