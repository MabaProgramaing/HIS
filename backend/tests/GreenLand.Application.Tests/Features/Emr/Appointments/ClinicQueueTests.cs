using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Appointments.Commands;
using GreenLand.Application.Features.Emr.Queue;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.Appointments;

public class ClinicQueueTests : IDisposable
{
    // Sunday 4 October 2026, 08:00 in Palestine (UTC+3).
    private static readonly DateTimeOffset Now = new(2026, 10, 4, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 10, 4);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly Guid _providerId;
    private readonly Guid _orthoId;
    private readonly Guid _roomId;
    private readonly List<Guid> _patients = [];

    public ClinicQueueTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var provider = AppUser.Create("dr.ahmad", "hash", PersonName.Create("Ahmad", "Hassan"), ContactInfo.Create("ahmad@example.com"));
        db.AppUsers.Add(provider);

        foreach (var (first, last) in new[] { ("Omar", "Khalil"), ("Sara", "Nasser"), ("Yousef", "Odeh"), ("Lina", "Haddad") })
        {
            var patient = Patient.Create(PersonName.Create(first, last), new DateOnly(1980, 1, 1), BiologicalSex.Male);
            db.Patients.Add(patient);
            _patients.Add(patient.Id);
        }

        db.SaveChanges();
        _providerId = provider.Id;
        _orthoId = Item("department", "ORTHO");
        _roomId = Item("clinic-room", "ROOM-3");
        db.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private Guid Item(string catalog, string code)
    {
        var catalogId = _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == catalog).Id;
        return _fixture.DbContext.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == code).Id;
    }

    private static DateTimeOffset Local(int hour, int minute = 0) => new(2026, 10, 4, hour, minute, 0, TimeSpan.FromHours(3));

    private Guid BookToday(Guid patientId, int hour, int minute = 0)
    {
        var start = Local(hour, minute);
        var appointment = Appointment.Book(patientId, _providerId, _orthoId, "Orthopedics", start, start.AddMinutes(15), Today);
        _fixture.DbContext.Appointments.Add(appointment);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return appointment.Id;
    }

    private async Task<int> CheckIn(Guid appointmentId, ClinicQueuePriority priority = ClinicQueuePriority.Normal)
    {
        var result = await new CheckInAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CheckInAppointmentCommand(appointmentId, priority), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private async Task<Result<ClinicQueueTicketDto>> WalkIn(Guid patientId, ClinicQueuePriority priority = ClinicQueuePriority.Normal)
    {
        var result = await new AddWalkInCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new AddWalkInCommand(patientId, _providerId, _orthoId, priority), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private async Task<ClinicQueueDto> Queue(bool includeFinished = false) =>
        (await new GetClinicQueueQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetClinicQueueQuery(IncludeFinished: includeFinished), CancellationToken.None)).Value;

    private async Task<Result<ClinicQueueCalledDto>> CallNext(bool finishCurrent = false)
    {
        var result = await new CallNextPatientCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CallNextPatientCommand(_providerId, _roomId, finishCurrent), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private async Task<Result> Act(Guid id, ClinicQueueAction action, ClinicQueuePriority? priority = null)
    {
        var result = await new UpdateQueueEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new UpdateQueueEntryCommand(id, action, Priority: priority), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    [Fact]
    public async Task CheckInsAndWalkIns_ShareOneTicketSequence_PerDoctorPerDay()
    {
        Assert.Equal(1, await CheckIn(BookToday(_patients[0], 9)));
        Assert.Equal(2, (await WalkIn(_patients[1])).Value.TicketNumber);
        Assert.Equal(3, await CheckIn(BookToday(_patients[2], 9, 15)));

        var queue = await Queue();
        Assert.Equal([1, 2, 3], queue.Entries.Select(e => e.TicketNumber).Order());
        Assert.All(queue.Entries, e => Assert.Equal("Waiting", e.Status));
        Assert.Equal(3, Assert.Single(queue.Doctors).Waiting);
    }

    [Fact]
    public async Task Queue_PutsPriorityFirst_AndAnEarlyAppointmentAtItsTime()
    {
        // 08:00: an appointment patient for 09:00 arrives early; walk-ins come at 08:10 and 08:20.
        await CheckIn(BookToday(_patients[0], 9));
        _clock.UtcNow = Now.AddMinutes(10);
        await WalkIn(_patients[1]);
        _clock.UtcNow = Now.AddMinutes(20);
        await WalkIn(_patients[2], ClinicQueuePriority.Priority);

        var order = (await Queue()).Entries.OrderBy(e => e.Position).Select(e => e.PatientId).ToList();

        Assert.Equal([_patients[2], _patients[1], _patients[0]], order);
    }

    [Fact]
    public async Task CallNext_CallsToARoom_FinishesTheCurrentPatient_AndSaysWhenNobodyWaits()
    {
        var first = (await WalkIn(_patients[0])).Value;
        _clock.UtcNow = Now.AddMinutes(1);
        await WalkIn(_patients[1]);

        _clock.UtcNow = Now.AddMinutes(12);
        var called = await CallNext();
        Assert.True(called.IsSuccess);
        Assert.Equal(first.Id, called.Value.Id);
        Assert.Equal("Clinic room 3", called.Value.Room);

        Assert.True((await Act(first.Id, ClinicQueueAction.Start)).IsSuccess);

        var second = await CallNext(finishCurrent: true);
        Assert.Equal(2, second.Value.TicketNumber);

        var queue = await Queue(includeFinished: true);
        Assert.Equal("Completed", queue.Entries.Single(e => e.Id == first.Id).Status);
        Assert.Equal(12, queue.Entries.Single(e => e.Id == first.Id).WaitingMinutes);
        Assert.Equal(1, queue.Doctors.Single().Seen);

        Assert.Equal(ClinicQueue.QueueEmpty.Code, (await CallNext()).FirstError.Code);
    }

    [Fact]
    public async Task SkippedPatients_GoBackToTheirPlace_AndCannotBeStartedWhileSkipped()
    {
        var ticket = (await WalkIn(_patients[0])).Value;
        await CallNext();

        Assert.True((await Act(ticket.Id, ClinicQueueAction.Skip)).IsSuccess);
        Assert.Equal("ClinicQueue.InvalidStatus", (await Act(ticket.Id, ClinicQueueAction.Start)).FirstError.Code);
        Assert.Equal(ClinicQueue.QueueEmpty.Code, (await CallNext()).FirstError.Code);

        Assert.True((await Act(ticket.Id, ClinicQueueAction.Requeue)).IsSuccess);
        Assert.Equal(ticket.Id, (await CallNext()).Value.Id);
        Assert.Equal(2, _fixture.DbContext.ClinicQueueEntries.Single().CallCount);
    }

    [Fact]
    public async Task AWalkIn_CannotQueueTwice_ForTheSameDoctor()
    {
        Assert.True((await WalkIn(_patients[0])).IsSuccess);
        Assert.Equal("ClinicQueue.AlreadyQueued", (await WalkIn(_patients[0])).FirstError.Code);
    }

    [Fact]
    public async Task CancellingACheckedInAppointment_TakesThePatientOutOfTheQueue()
    {
        var appointmentId = BookToday(_patients[0], 9);
        await CheckIn(appointmentId);

        var reason = Item("reason-appointment-cancellation", "PATIENT-REQUEST");
        var cancel = await new CancelAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelAppointmentCommand(appointmentId, reason), CancellationToken.None);
        Assert.True(cancel.IsSuccess);

        Assert.Equal(ClinicQueueStatus.Left, _fixture.DbContext.ClinicQueueEntries.Single().Status);
        Assert.Empty((await Queue()).Entries);
    }

    [Fact]
    public async Task Display_ShowsTicketsAndRooms_NeverPatientNames()
    {
        await WalkIn(_patients[0]);
        await WalkIn(_patients[1]);
        await WalkIn(_patients[2]);
        await CallNext();

        var display = (await new GetQueueDisplayQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetQueueDisplayQuery(), CancellationToken.None)).Value;

        var call = Assert.Single(display.Calls);
        Assert.Equal(1, call.TicketNumber);
        Assert.Equal("عيادة 3", call.RoomAr);
        Assert.Equal([2, 3], Assert.Single(display.Doctors).NextTickets);
        Assert.DoesNotContain(typeof(QueueDisplayCallDto).GetProperties(), p => p.Name.Contains("Patient"));
    }

    [Fact]
    public async Task SetPriority_MovesAPatientUpTheQueue()
    {
        await WalkIn(_patients[0]);
        _clock.UtcNow = Now.AddMinutes(5);
        var late = (await WalkIn(_patients[1])).Value;

        Assert.True((await Act(late.Id, ClinicQueueAction.SetPriority, ClinicQueuePriority.Urgent)).IsSuccess);

        Assert.Equal(late.Id, (await CallNext()).Value.Id);
    }
}
