using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;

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

    [Fact]
    public void Complete_WithDisposition_SetsDispositionAndNotes()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Emergency, "Chest pain", "Main Hospital", startedAt);

        encounter.Complete(startedAt.AddHours(2), EncounterDispositionType.AdmittedAsInpatient, "Admitted to cardiology for observation");

        Assert.Equal(EncounterDispositionType.AdmittedAsInpatient, encounter.Disposition);
        Assert.Equal("Admitted to cardiology for observation", encounter.DispositionNotes);
    }

    [Fact]
    public void Complete_WithoutDisposition_LeavesDispositionNull()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Outpatient, "Follow-up", "Main Hospital", startedAt);

        encounter.Complete(startedAt.AddHours(1));

        Assert.Null(encounter.Disposition);
        Assert.Null(encounter.DispositionNotes);
    }

    [Fact]
    public void Transfer_UpdatesDepartmentAndLocation()
    {
        var encounter = Encounter.Create(
            Guid.NewGuid(), EncounterType.Inpatient, "Pneumonia", "Main Hospital", DateTimeOffset.UtcNow,
            department: "Emergency", location: "ED-Bay-3");

        encounter.Transfer("ICU", "ICU-Room-5", "Respiratory decompensation", DateTimeOffset.UtcNow);

        Assert.Equal("ICU", encounter.Department);
        Assert.Equal("ICU-Room-5", encounter.Location);
    }

    [Fact]
    public void Transfer_RaisesDomainEventWithFromAndToValues()
    {
        var encounter = Encounter.Create(
            Guid.NewGuid(), EncounterType.Inpatient, "Pneumonia", "Main Hospital", DateTimeOffset.UtcNow,
            department: "Emergency", location: "ED-Bay-3");
        encounter.ClearDomainEvents();

        encounter.Transfer("ICU", "ICU-Room-5", "Respiratory decompensation", DateTimeOffset.UtcNow);

        var domainEvent = Assert.Single(encounter.DomainEvents);
        var transferredEvent = Assert.IsType<EncounterTransferredDomainEvent>(domainEvent);
        Assert.Equal("Emergency", transferredEvent.FromDepartment);
        Assert.Equal("ICU", transferredEvent.ToDepartment);
        Assert.Equal("ED-Bay-3", transferredEvent.FromLocation);
        Assert.Equal("ICU-Room-5", transferredEvent.ToLocation);
    }

    [Fact]
    public void Transfer_WithNoActualChange_Throws()
    {
        var encounter = Encounter.Create(
            Guid.NewGuid(), EncounterType.Inpatient, "Pneumonia", "Main Hospital", DateTimeOffset.UtcNow,
            department: "ICU", location: "ICU-Room-5");

        Assert.Throws<ArgumentException>(() => encounter.Transfer("ICU", "ICU-Room-5", "reason", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Transfer_WithEmptyReason_Throws()
    {
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Inpatient, "Pneumonia", "Main Hospital", DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => encounter.Transfer("ICU", "ICU-Room-5", " ", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Transfer_BeforeCompletion_ThrowsWhenNotInProgress()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var encounter = Encounter.Create(Guid.NewGuid(), EncounterType.Inpatient, "Pneumonia", "Main Hospital", startedAt);
        encounter.Complete(startedAt.AddHours(1));

        Assert.Throws<InvalidOperationException>(() => encounter.Transfer("ICU", "ICU-Room-5", "reason", startedAt.AddHours(2)));
    }
}
