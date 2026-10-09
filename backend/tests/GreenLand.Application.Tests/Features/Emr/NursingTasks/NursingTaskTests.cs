using GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;
using GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;
using GreenLand.Application.Features.Emr.Adt.Commands.TransferAdmission;
using GreenLand.Application.Features.Emr.NursingTasks;
using GreenLand.Application.Features.Workflow.QueueTasks;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.NursingTasks;

/// <summary>
/// Nursing tasks are queue tasks on the shared platform: queued on the patient's ward, repeating, closed with
/// a reason, following the patient between wards, and escalated when late -- first to the nurse who has the
/// task, then to the ward's charge nurse (or the nursing supervisors when nobody is in charge).
/// </summary>
public class NursingTaskTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 8, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _patientId;
    private readonly Guid _nurseId;
    private readonly Guid _chargeNurseId;
    private readonly Guid _supervisorId;
    private readonly Guid _wardId;
    private readonly Guid _otherWardBedId;
    private readonly Guid _admissionId;
    private readonly Guid _repositionId;
    private readonly Guid _woundId;

    public NursingTaskTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        var charge = AppUser.Create("nurse.rana", "hash", PersonName.Create("Rana", "Odeh"), ContactInfo.Create("rana@example.com"));
        var supervisor = AppUser.Create("nurse.head", "hash", PersonName.Create("Huda", "Amer"), ContactInfo.Create("huda@example.com"));
        var permission = Permission.Create(NursingTaskPermissions.Supervise, "Supervise nursing tasks");
        var role = Role.Create("Nursing Supervisor", "Supervises ward nursing work");
        role.ReplacePermissions([permission]);
        supervisor.AssignRole(role);
        db.Permissions.Add(permission);
        db.Roles.Add(role);
        db.AppUsers.AddRange(nurse, charge, supervisor);

        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1950, 1, 1), BiologicalSex.Female);
        var visit = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", Now);
        db.Patients.Add(patient);
        db.Encounters.Add(visit);

        var ward = Ward.Create("MED1", "Medical Ward 1", "قسم الباطنية 1");
        var room = Room.Create(ward.Id, "101");
        var bed = Bed.Create(room.Id, "A");
        var otherWard = Ward.Create("SURG1", "Surgical Ward 1");
        var otherRoom = Room.Create(otherWard.Id, "201");
        var otherBed = Bed.Create(otherRoom.Id, "B");
        db.Wards.AddRange(ward, otherWard);
        db.Rooms.AddRange(room, otherRoom);
        db.Beds.AddRange(bed, otherBed);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _currentUser.UserId = nurse.Id;
        var admitted = new AdmitPatientCommandHandler(_fixture.UnitOfWork, db, _currentUser, _clock).Handle(
            new AdmitPatientCommand(patient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, bed.Id, visit.Id),
            CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(admitted.IsSuccess, admitted.IsFailure ? admitted.FirstError.Message : null);
        db.ChangeTracker.Clear();

        var catalogId = db.ClinicalCatalogs.Single(c => c.Code == NursingTaskQueue.TypeCatalog).Id;
        _repositionId = db.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "REPOSITION").Id;
        _woundId = db.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "WOUND-DRESSING").Id;

        _patientId = patient.Id;
        _nurseId = nurse.Id;
        _chargeNurseId = charge.Id;
        _supervisorId = supervisor.Id;
        _wardId = ward.Id;
        _otherWardBedId = otherBed.Id;
        _admissionId = admitted.Value;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<Guid> Create(Guid typeId, DateTimeOffset due, int? every = null, DateTimeOffset? until = null, bool mine = false)
    {
        var result = await new CreateNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new CreateNursingTaskCommand(_patientId, typeId, due, RepeatEveryMinutes: every, RepeatUntil: until, AssignToMe: mine),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private QueueTask Stored(Guid id) => _fixture.DbContext.QueueTasks.Single(t => t.Id == id);

    private Task<int> Sweep() =>
        new EscalateOverdueQueueTasksCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, [new NursingTaskEscalationPolicy(_fixture.DbContext)])
            .Handle(new EscalateOverdueQueueTasksCommand(), CancellationToken.None)
            .ContinueWith(t => t.Result.Value);

    private List<Guid> Notified(string category) =>
        [.. _fixture.DbContext.WorkflowNotifications.Where(n => n.Category == category).Select(n => n.RecipientId)];

    [Fact]
    public async Task ATask_IsQueuedOnThePatientsWard_WithItsTypesGracePeriod()
    {
        Assert.True((await new SetNursingTaskGraceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetNursingTaskGraceCommand(_woundId, 90), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var wound = Stored(await Create(_woundId, Now.AddHours(2)));
        var turn = Stored(await Create(_repositionId, Now.AddHours(1)));

        Assert.Equal(NursingTaskQueue.QueueFor(_wardId), wound.QueueKey);
        Assert.Equal("Wound dressing change", wound.Title);
        Assert.Equal(90, wound.GraceMinutes);
        Assert.Equal(NursingTaskTypeSetting.DefaultGraceMinutes, turn.GraceMinutes);
        Assert.Equal(QueueTaskStatus.Open, turn.Status);

        var worklist = (await new GetWardNursingWorklistQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetWardNursingWorklistQuery(_wardId), CancellationToken.None)).Value;
        Assert.Equal(2, worklist.Tasks.Count);
        Assert.All(worklist.Tasks, t => Assert.Equal("A", t.Bed));
        Assert.Equal("Reposition patient (pressure care)", worklist.Tasks[0].Title);
    }

    [Fact]
    public async Task ARepeatingTask_QueuesItsNextOccurrence_WhenDoneOrSkipped_UntilItsEnd()
    {
        var first = await Create(_repositionId, Now, every: 120, until: Now.AddHours(4));

        Assert.True((await new CompleteNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new CompleteNursingTaskCommand(first, "Turned to left side"), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = _fixture.DbContext.QueueTasks.Single(t => t.Status == QueueTaskStatus.Open);
        Assert.Equal(Now.AddHours(2), second.DueAt);
        Assert.Equal(first, second.SeriesId);

        var catalogId = _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == NursingTaskQueue.CancellationCatalog).Id;
        var refused = _fixture.DbContext.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "PATIENT-REFUSED").Id;

        Assert.True((await new CancelNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new CancelNursingTaskCommand(second.Id, refused), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var third = _fixture.DbContext.QueueTasks.Single(t => t.Status == QueueTaskStatus.Open);
        Assert.Equal(Now.AddHours(4), third.DueAt);

        // The last occurrence: nothing comes after it.
        Assert.True((await new CompleteNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new CompleteNursingTaskCommand(third.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.DoesNotContain(_fixture.DbContext.QueueTasks.ToList(), t => t.IsOpen);
        Assert.Equal("Patient refused", Stored(second.Id).CancellationReason);
    }

    [Fact]
    public async Task ALateTask_GoesToItsNurse_ThenToTheChargeNurse_Once()
    {
        _currentUser.UserId = _chargeNurseId;
        Assert.True((await new TakeWardChargeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new TakeWardChargeCommand(_wardId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        _currentUser.UserId = _nurseId;

        var id = await Create(_repositionId, Now.AddMinutes(10), mine: true);

        Assert.Equal(0, await Sweep());

        _clock.UtcNow = Now.AddMinutes(15);
        Assert.Equal(1, await Sweep());
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1, Stored(id).EscalationLevel);
        Assert.Equal([_nurseId], Notified("sla-reminder"));

        Assert.Equal(0, await Sweep());

        _clock.UtcNow = Now.AddMinutes(10 + NursingTaskTypeSetting.DefaultGraceMinutes);
        Assert.Equal(1, await Sweep());
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(2, Stored(id).EscalationLevel);
        Assert.Equal([_chargeNurseId], Notified("escalation"));

        var notification = _fixture.DbContext.WorkflowNotifications.Single(n => n.Category == "escalation");
        Assert.Equal("nursingTaskEscalated", notification.TitleKey);
        Assert.Equal(NursingTaskQueue.DeepLink(_patientId), notification.DeepLink);
    }

    [Fact]
    public async Task WithNobodyInCharge_TheSupervisorsHear()
    {
        await Create(_repositionId, Now.AddMinutes(-60));

        Assert.Equal(1, await Sweep());

        // Unassigned and long past its grace: straight to the second level, to the supervisors.
        Assert.Equal([_supervisorId], Notified("escalation"));
        Assert.Empty(Notified("sla-reminder"));
    }

    [Fact]
    public async Task OpenWork_FollowsThePatientToAnotherWard_AndClosesOnDischarge()
    {
        var id = await Create(_woundId, Now.AddHours(1));

        Assert.True((await new TransferAdmissionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new TransferAdmissionCommand(_admissionId, ToBedId: _otherWardBedId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var moved = Stored(id);
        Assert.NotEqual(NursingTaskQueue.QueueFor(_wardId), moved.QueueKey);
        Assert.Empty((await new GetWardNursingWorklistQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetWardNursingWorklistQuery(_wardId), CancellationToken.None)).Value.Tasks);

        Assert.True((await new DischargeAdmissionCommandHandler(_fixture.UnitOfWork, _clock, _fixture.DbContext, _currentUser)
            .Handle(new DischargeAdmissionCommand(_admissionId, EncounterDispositionType.Home), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(QueueTaskStatus.Cancelled, Stored(id).Status);
        Assert.Equal("Patient discharged", Stored(id).CancellationReason);
    }

    [Fact]
    public async Task OnlyAnAdmittedPatient_GetsNursingTasks_AndATakenTaskStaysWithItsNurse()
    {
        var other = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(other);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var refused = await new CreateNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new CreateNursingTaskCommand(other.Id, _repositionId, Now.AddHours(1)), CancellationToken.None);
        Assert.Equal("NursingTask.NotAdmitted", refused.FirstError.Code);

        var id = await Create(_repositionId, Now.AddHours(1), mine: true);
        _currentUser.UserId = _chargeNurseId;

        var taken = await new ClaimNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new ClaimNursingTaskCommand(id), CancellationToken.None);
        Assert.Equal("NursingTask.InvalidStatus", taken.FirstError.Code);

        // A supervisor can still hand it over.
        Assert.True((await new AssignNursingTaskCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new AssignNursingTaskCommand(id, _chargeNurseId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(_chargeNurseId, Stored(id).AssigneeId);
    }
}
