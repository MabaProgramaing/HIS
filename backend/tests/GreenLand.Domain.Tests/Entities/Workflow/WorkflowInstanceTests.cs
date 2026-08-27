using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Domain.Tests.Entities.Workflow;

public class WorkflowInstanceTests
{
    private static WorkflowInstance CreateRunning() =>
        WorkflowInstance.Create(
            Guid.NewGuid(), Guid.NewGuid(), "hr-leave-approval", "hr", "LeaveRequest",
            "entity-1", "req-1", "{}", Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Create_SetsActiveBusinessKeyAndRunningStatus()
    {
        var instance = CreateRunning();

        Assert.Equal(WorkflowInstanceStatus.Running, instance.Status);
        Assert.Equal("hr-leave-approval|hr|entity-1|req-1", instance.ActiveBusinessKey);
        Assert.True(instance.IsActive);
    }

    [Fact]
    public void Complete_ClearsActiveBusinessKeyAndCurrentStep()
    {
        var instance = CreateRunning();
        instance.MoveToStep("managerApproval");

        instance.Complete(DateTimeOffset.UtcNow);

        Assert.Equal(WorkflowInstanceStatus.Completed, instance.Status);
        Assert.Null(instance.ActiveBusinessKey);
        Assert.Null(instance.CurrentStepKey);
        Assert.False(instance.IsActive);
    }

    [Fact]
    public void Terminate_Twice_Throws()
    {
        var instance = CreateRunning();
        instance.Complete(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => instance.Cancel(DateTimeOffset.UtcNow, "late"));
    }

    [Fact]
    public void MoveToStep_AfterTerminal_Throws()
    {
        var instance = CreateRunning();
        instance.RejectTerminal(DateTimeOffset.UtcNow, "rejected by manager");

        Assert.Throws<InvalidOperationException>(() => instance.MoveToStep("hrApproval"));
    }

    [Fact]
    public void Fail_RequiresReason()
    {
        var instance = CreateRunning();

        Assert.Throws<ArgumentException>(() => instance.Fail(DateTimeOffset.UtcNow, " "));
    }
}
