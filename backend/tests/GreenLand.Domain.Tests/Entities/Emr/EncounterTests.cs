using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class EncounterTests
{
    [Fact]
    public void Create_SetsStatusInProgress()
    {
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);

        Assert.Equal(EncounterStatus.InProgress, encounter.Status);
        Assert.Single(encounter.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyPatientId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Encounter.Create(Guid.Empty, EncounterType.Outpatient, "Reason", "Facility", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_SetsStatusCompletedAndEndedAt()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Reason", "Facility", startedAt);

        var endedAt = startedAt.AddHours(1);
        encounter.Complete(endedAt);

        Assert.Equal(EncounterStatus.Completed, encounter.Status);
        Assert.Equal(endedAt, encounter.EndedAt);
    }

    [Fact]
    public void Complete_WithEndTimeBeforeStart_Throws()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Reason", "Facility", startedAt);

        Assert.Throws<ArgumentException>(() => encounter.Complete(startedAt.AddHours(-1)));
    }

    [Fact]
    public void Complete_AlreadyCompleted_ThrowsInvalidOperation()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Reason", "Facility", startedAt);
        encounter.Complete(startedAt.AddHours(1));

        Assert.Throws<InvalidOperationException>(() => encounter.Complete(startedAt.AddHours(2)));
    }

    [Fact]
    public void Cancel_SetsStatusCancelled()
    {
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Reason", "Facility", DateTimeOffset.UtcNow);

        encounter.Cancel("Patient no-show");

        Assert.Equal(EncounterStatus.Cancelled, encounter.Status);
    }

    [Fact]
    public void Cancel_AfterCompletion_ThrowsInvalidOperation()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Reason", "Facility", startedAt);
        encounter.Complete(startedAt.AddHours(1));

        Assert.Throws<InvalidOperationException>(() => encounter.Cancel("too late"));
    }
}
