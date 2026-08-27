using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class KnowledgeTransferTaskTests
{
    [Fact]
    public void Create_Valid_StartsPending()
    {
        var task = KnowledgeTransferTask.Create(Guid.NewGuid(), "Hand off payroll batch approvals", Guid.NewGuid(), new DateOnly(2026, 9, 1));

        Assert.Equal(KnowledgeTransferTaskStatus.Pending, task.Status);
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void Create_WithEmptyCaseId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            KnowledgeTransferTask.Create(Guid.Empty, "Hand off payroll batch approvals", null, new DateOnly(2026, 9, 1)));
    }

    [Fact]
    public void Create_WithEmptyDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() => KnowledgeTransferTask.Create(Guid.NewGuid(), " ", null, new DateOnly(2026, 9, 1)));
    }

    [Fact]
    public void Create_WithNoSuccessor_IsAllowed()
    {
        var task = KnowledgeTransferTask.Create(Guid.NewGuid(), "Document ad-hoc reports", null, new DateOnly(2026, 9, 1));

        Assert.Null(task.SuccessorEmployeeId);
    }

    [Fact]
    public void Complete_FromPending_MovesToCompletedAndSetsCompletedAt()
    {
        var task = KnowledgeTransferTask.Create(Guid.NewGuid(), "Hand off payroll batch approvals", Guid.NewGuid(), new DateOnly(2026, 9, 1));

        task.Complete(DateTimeOffset.UtcNow);

        Assert.Equal(KnowledgeTransferTaskStatus.Completed, task.Status);
        Assert.NotNull(task.CompletedAt);
    }

    [Fact]
    public void Complete_WhenAlreadyCompleted_Throws()
    {
        var task = KnowledgeTransferTask.Create(Guid.NewGuid(), "Hand off payroll batch approvals", Guid.NewGuid(), new DateOnly(2026, 9, 1));
        task.Complete(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => task.Complete(DateTimeOffset.UtcNow));
    }
}
