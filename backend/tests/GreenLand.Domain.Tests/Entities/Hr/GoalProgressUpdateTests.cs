using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class GoalProgressUpdateTests
{
    [Fact]
    public void Create_WithOutOfRangePercent_Throws()
    {
        Assert.Throws<ArgumentException>(() => GoalProgressUpdate.Create(Guid.NewGuid(), 101, null, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithEmptyUpdatedBy_Throws()
    {
        Assert.Throws<ArgumentException>(() => GoalProgressUpdate.Create(Guid.NewGuid(), 50, null, Guid.Empty, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_Valid_SetsFields()
    {
        var goalId = Guid.NewGuid();
        var updatedBy = Guid.NewGuid();
        var recordedAt = DateTimeOffset.UtcNow;

        var update = GoalProgressUpdate.Create(goalId, 45, "Evidence attached", updatedBy, recordedAt);

        Assert.Equal(goalId, update.GoalId);
        Assert.Equal(45m, update.ProgressPercent);
        Assert.Equal("Evidence attached", update.Evidence);
        Assert.Equal(updatedBy, update.UpdatedById);
        Assert.Equal(recordedAt, update.RecordedAt);
    }
}
