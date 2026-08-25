using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PipObjectiveTests
{
    [Fact]
    public void Create_Valid_StartsOpen()
    {
        var objective = PipObjective.Create(Guid.NewGuid(), "Submit reports on time", new DateOnly(2026, 2, 1));

        Assert.Equal(PipObjectiveStatus.Open, objective.Status);
    }

    [Fact]
    public void Complete_FromOpen_Succeeds()
    {
        var objective = PipObjective.Create(Guid.NewGuid(), "Submit reports on time", new DateOnly(2026, 2, 1));

        objective.Complete(DateTimeOffset.UtcNow);

        Assert.Equal(PipObjectiveStatus.Completed, objective.Status);
    }

    [Fact]
    public void Complete_WhenAlreadyCompleted_Throws()
    {
        var objective = PipObjective.Create(Guid.NewGuid(), "Submit reports on time", new DateOnly(2026, 2, 1));
        objective.Complete(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => objective.Complete(DateTimeOffset.UtcNow));
    }
}
