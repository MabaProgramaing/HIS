using GreenLand.Application.Features.Emr.Appointments.Commands;
using GreenLand.Application.Features.Emr.Appointments.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.Appointments;

public class AppointmentBookingTests : IDisposable
{
    // Sunday 4 October 2026, 08:00 in Palestine (UTC+3). The clinic below runs Sundays 08:00-12:00.
    private static readonly DateTimeOffset Now = new(2026, 10, 4, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly NextSunday = new(2026, 10, 11);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly Guid _providerId;
    private readonly Guid _otherProviderId;
    private readonly Guid _patientId;
    private readonly Guid _otherPatientId;
    private readonly Guid _orthoId;
    private readonly Guid _cardioId;
    private readonly Guid _scheduleId;

    public AppointmentBookingTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var provider = AppUser.Create("dr.ahmad", "hash", PersonName.Create("Ahmad", "Hassan"), ContactInfo.Create("ahmad@example.com"));
        var otherProvider = AppUser.Create("dr.lina", "hash", PersonName.Create("Lina", "Saleh"), ContactInfo.Create("lina@example.com"));
        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var otherPatient = Patient.Create(PersonName.Create("Sara", "Nasser"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.AppUsers.AddRange(provider, otherProvider);
        db.Patients.AddRange(patient, otherPatient);
        db.SaveChanges();

        _providerId = provider.Id;
        _otherProviderId = otherProvider.Id;
        _patientId = patient.Id;
        _otherPatientId = otherPatient.Id;
        _orthoId = DepartmentId("ORTHO");
        _cardioId = DepartmentId("CARDIO");

        var schedule = ClinicSchedule.Create(_providerId, _orthoId, "Orthopedics", DayOfWeek.Sunday, new TimeOnly(8, 0), new TimeOnly(12, 0), 15);
        db.ClinicSchedules.Add(schedule);
        db.SaveChanges();
        _scheduleId = schedule.Id;
        db.ChangeTracker.Clear();
    }

    private Guid DepartmentId(string code)
    {
        var catalogId = _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == "department").Id;
        return _fixture.DbContext.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == code).Id;
    }

    private Guid CancellationReasonId(string code)
    {
        var catalogId = _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == "reason-appointment-cancellation").Id;
        return _fixture.DbContext.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == code).Id;
    }

    /// <summary>A local clinic time on a date, as the instant a browser in Palestine would send.</summary>
    private static DateTimeOffset Local(DateOnly date, int hour, int minute = 0) =>
        new(date.Year, date.Month, date.Day, hour, minute, 0, TimeSpan.FromHours(3));

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Book(Guid patientId, DateTimeOffset start, Guid? providerId = null, Guid? departmentId = null) =>
        new BookAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new BookAppointmentCommand(patientId, providerId ?? _providerId, departmentId ?? _orthoId, start), CancellationToken.None);

    [Fact]
    public async Task Book_OnAClinicSlot_TakesTheSlotsLength_AndTheClinicDay()
    {
        var result = await Book(_patientId, Local(NextSunday, 9));

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var appointment = _fixture.DbContext.Appointments.Single();
        Assert.Equal(NextSunday, appointment.ClinicDate);
        Assert.Equal(TimeSpan.FromMinutes(15), appointment.EndAt - appointment.StartAt);
        Assert.Equal(_scheduleId, appointment.ClinicScheduleId);
        Assert.Equal("Orthopedics", appointment.Department);
        Assert.Equal(AppointmentStatus.Booked, appointment.Status);
    }

    [Fact]
    public async Task Book_RefusesATakenSlot_ADoubleBookedPatient_AndTimesThatAreNotSlots()
    {
        Assert.True((await Book(_patientId, Local(NextSunday, 9))).IsSuccess);

        var taken = await Book(_otherPatientId, Local(NextSunday, 9));
        Assert.Equal("Appointment.SlotTaken", taken.FirstError.Code);

        // Same patient, same time, a different doctor with no session that day: still one patient.
        var busy = await Book(_patientId, Local(NextSunday, 9, 5), _otherProviderId, _cardioId);
        Assert.Equal("Appointment.PatientBusy", busy.FirstError.Code);

        var notASlot = await Book(_otherPatientId, Local(NextSunday, 9, 7));
        Assert.Equal("Appointment.NotASlot", notASlot.FirstError.Code);

        var wrongClinic = await Book(_otherPatientId, Local(NextSunday, 10), departmentId: _cardioId);
        Assert.Equal("Appointment.WrongDepartment", wrongClinic.FirstError.Code);

        var past = await Book(_otherPatientId, Local(NextSunday.AddDays(-14), 9));
        Assert.Equal("Appointment.InPast", past.FirstError.Code);
    }

    [Fact]
    public async Task Book_OnADayWithNoSession_IsAnExtraBookingOfTheDefaultLength()
    {
        var monday = NextSunday.AddDays(1);
        var result = await Book(_patientId, Local(monday, 13, 10));

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var appointment = _fixture.DbContext.Appointments.Single();
        Assert.Null(appointment.ClinicScheduleId);
        Assert.Equal(monday, appointment.ClinicDate);
        Assert.Equal(TimeSpan.FromMinutes(15), appointment.EndAt - appointment.StartAt);
    }

    [Fact]
    public async Task Slots_ListTheSession_MarkingTakenOnes()
    {
        Assert.True((await Book(_patientId, Local(NextSunday, 9))).IsSuccess);

        var slots = (await new GetAvailableSlotsQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetAvailableSlotsQuery(_providerId, NextSunday), CancellationToken.None)).Value;

        Assert.Equal(16, slots.Count); // 08:00-12:00 in 15-minute slots
        Assert.Equal(Local(NextSunday, 8), slots[0].StartAt);
        Assert.False(slots.Single(s => s.StartAt == Local(NextSunday, 9)).IsAvailable);
        Assert.Equal(15, slots.Count(s => s.IsAvailable));

        var monday = (await new GetAvailableSlotsQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetAvailableSlotsQuery(_providerId, NextSunday.AddDays(1)), CancellationToken.None)).Value;
        Assert.Empty(monday);
    }

    [Fact]
    public async Task CheckIn_IsSameDayOnly_AndNumbersArrivalsInOrder()
    {
        var today = DateOnly.FromDateTime(Now.ToOffset(TimeSpan.FromHours(3)).DateTime);
        _clock.UtcNow = Now.AddMinutes(-30); // 07:30 local, before the first slot, so both are bookable
        var first = (await Book(_patientId, Local(today, 9))).Value;
        var second = (await Book(_otherPatientId, Local(today, 8, 45))).Value;
        var tomorrow = (await Book(_patientId, Local(NextSunday, 10))).Value;
        _clock.UtcNow = Now;

        var checkIn = new CheckInAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        Assert.Equal(1, (await checkIn.Handle(new CheckInAppointmentCommand(first), CancellationToken.None)).Value);
        Assert.Equal(2, (await checkIn.Handle(new CheckInAppointmentCommand(second), CancellationToken.None)).Value);

        var early = await checkIn.Handle(new CheckInAppointmentCommand(tomorrow), CancellationToken.None);
        Assert.Equal("Appointment.NotToday", early.FirstError.Code);

        var twice = await checkIn.Handle(new CheckInAppointmentCommand(first), CancellationToken.None);
        Assert.Equal("Appointment.InvalidStatus", twice.FirstError.Code);
    }

    [Fact]
    public async Task Cancel_WithACodedReason_FreesTheSlotForSomeoneElse()
    {
        var id = (await Book(_patientId, Local(NextSunday, 9))).Value;

        var cancel = await new CancelAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelAppointmentCommand(id, CancellationReasonId("PATIENT-REQUEST")), CancellationToken.None);
        Assert.True(cancel.IsSuccess, cancel.IsFailure ? cancel.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelled = _fixture.DbContext.Appointments.Single(a => a.Id == id);
        Assert.Equal(AppointmentStatus.Cancelled, cancelled.Status);
        Assert.Equal("Patient request", cancelled.CancellationReason);

        Assert.True((await Book(_otherPatientId, Local(NextSunday, 9))).IsSuccess);
    }

    [Fact]
    public async Task Complete_LinksTheVisit_OnlyForTheSamePatient()
    {
        var id = (await Book(_patientId, Local(NextSunday, 9))).Value;
        var theirs = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", Now);
        var someoneElses = Encounter.Create(_otherPatientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", Now);
        _fixture.DbContext.Encounters.AddRange(theirs, someoneElses);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new CompleteAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);

        var wrong = await handler.Handle(new CompleteAppointmentCommand(id, someoneElses.Id), CancellationToken.None);
        Assert.Equal("Appointment.InvalidEncounter", wrong.FirstError.Code);

        var right = await handler.Handle(new CompleteAppointmentCommand(id, theirs.Id), CancellationToken.None);
        Assert.True(right.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(theirs.Id, _fixture.DbContext.Appointments.Single(a => a.Id == id).EncounterId);
    }

    [Fact]
    public async Task Reschedule_MovesABookedAppointment_ToAnotherFreeSlot()
    {
        var id = (await Book(_patientId, Local(NextSunday, 9))).Value;
        Assert.True((await Book(_otherPatientId, Local(NextSunday, 9, 15))).IsSuccess);

        var handler = new RescheduleAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);

        var onto = await handler.Handle(new RescheduleAppointmentCommand(id, Local(NextSunday, 9, 15)), CancellationToken.None);
        Assert.Equal("Appointment.SlotTaken", onto.FirstError.Code);

        var moved = await handler.Handle(new RescheduleAppointmentCommand(id, Local(NextSunday, 11)), CancellationToken.None);
        Assert.True(moved.IsSuccess, moved.IsFailure ? moved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(Local(NextSunday, 11), _fixture.DbContext.Appointments.Single(a => a.Id == id).StartAt);
    }

    [Fact]
    public async Task ClinicSchedule_RefusesASecondSessionAtTheSameHours()
    {
        var handler = new CreateClinicScheduleCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var overlap = await handler.Handle(new CreateClinicScheduleCommand(
            _providerId, _orthoId, DayOfWeek.Sunday, new TimeOnly(11, 0), new TimeOnly(13, 0), 15), CancellationToken.None);
        Assert.Equal("ClinicSchedule.Overlap", overlap.FirstError.Code);

        var afternoon = await handler.Handle(new CreateClinicScheduleCommand(
            _providerId, _orthoId, DayOfWeek.Sunday, new TimeOnly(12, 0), new TimeOnly(14, 0), 15), CancellationToken.None);
        Assert.True(afternoon.IsSuccess, afternoon.IsFailure ? afternoon.FirstError.Message : null);
    }

    [Fact]
    public async Task DayBoard_ListsTheDaysAppointments_EarliestFirst_WithNames()
    {
        Assert.True((await Book(_patientId, Local(NextSunday, 10))).IsSuccess);
        Assert.True((await Book(_otherPatientId, Local(NextSunday, 8, 30))).IsSuccess);

        var board = (await new ListAppointmentsQueryHandler(_fixture.DbContext)
            .Handle(new ListAppointmentsQuery(NextSunday, NextSunday), CancellationToken.None)).Value;

        Assert.Equal(["Sara Nasser", "Omar Khalil"], board.Select(a => a.PatientName));
        Assert.All(board, a => Assert.Equal("Ahmad Hassan", a.ProviderName));
    }

    public void Dispose() => _fixture.Dispose();
}
