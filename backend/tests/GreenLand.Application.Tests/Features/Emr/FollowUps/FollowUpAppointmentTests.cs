using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Appointments.Commands;
using GreenLand.Application.Features.Emr.FollowUps.Commands;
using GreenLand.Application.Features.Emr.FollowUps.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.FollowUps;

/// <summary>
/// A follow-up is fulfilled by a real appointment, not a typed reference: booking from the follow-up links
/// it, attending completes it, and a cancelled or missed appointment puts it back to planned.
/// </summary>
public class FollowUpAppointmentTests : IDisposable
{
    // Sunday 4 October 2026, 08:00 in Palestine (UTC+3). The clinic below runs Sundays 08:00-12:00.
    private static readonly DateTimeOffset Now = new(2026, 10, 4, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly NextSunday = new(2026, 10, 11);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly Guid _providerId;
    private readonly Guid _patientId;
    private readonly Guid _otherPatientId;
    private readonly Guid _orthoId;
    private readonly Guid _followUpId;

    public FollowUpAppointmentTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var provider = AppUser.Create("dr.ahmad", "hash", PersonName.Create("Ahmad", "Hassan"), ContactInfo.Create("ahmad@example.com"));
        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var other = Patient.Create(PersonName.Create("Sara", "Nasser"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.AppUsers.Add(provider);
        db.Patients.AddRange(patient, other);
        db.SaveChanges();

        var catalogId = db.ClinicalCatalogs.Single(c => c.Code == "department").Id;
        _orthoId = db.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "ORTHO").Id;

        db.ClinicSchedules.Add(ClinicSchedule.Create(provider.Id, _orthoId, "Orthopedics", DayOfWeek.Sunday, new TimeOnly(8, 0), new TimeOnly(12, 0), 15));
        var followUp = FollowUp.Create(patient.Id, "Orthopedics", NextSunday, reason: "Fracture review");
        db.FollowUps.Add(followUp);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _providerId = provider.Id;
        _patientId = patient.Id;
        _otherPatientId = other.Id;
        _followUpId = followUp.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private static DateTimeOffset Local(DateOnly date, int hour) => new(date.Year, date.Month, date.Day, hour, 0, 0, TimeSpan.FromHours(3));

    private async Task<Result<Guid>> Book(Guid patientId, int hour, Guid? followUpId)
    {
        var result = await new BookAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock).Handle(
            new BookAppointmentCommand(patientId, _providerId, _orthoId, Local(NextSunday, hour), FollowUpId: followUpId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private FollowUp Stored() => _fixture.DbContext.FollowUps.Single(f => f.Id == _followUpId);

    [Fact]
    public async Task BookingFromTheFollowUp_SchedulesIt_WithTheAppointment()
    {
        var booked = await Book(_patientId, 9, _followUpId);
        Assert.True(booked.IsSuccess, booked.IsFailure ? booked.FirstError.Message : null);

        Assert.Equal(FollowUpStatus.Scheduled, Stored().Status);
        Assert.Equal(booked.Value, Stored().AppointmentId);

        var listed = Assert.Single((await new ListFollowUpsForPatientQueryHandler(_fixture.DbContext)
            .Handle(new ListFollowUpsForPatientQuery(_patientId), CancellationToken.None)).Value);
        Assert.Equal(booked.Value, listed.AppointmentId);
        Assert.Equal("Orthopedics", listed.AppointmentDepartment);
        Assert.Equal(nameof(AppointmentStatus.Booked), listed.AppointmentStatus);
    }

    [Fact]
    public async Task AFollowUp_CannotBeBookedForAnotherPatient()
    {
        var booked = await Book(_otherPatientId, 9, _followUpId);

        Assert.Equal("Appointment.InvalidFollowUp", booked.FirstError.Code);
        Assert.Empty(_fixture.DbContext.Appointments);
        Assert.Equal(FollowUpStatus.Planned, Stored().Status);
    }

    [Fact]
    public async Task AnExistingAppointment_CanBeLinked_ButOnlyTheSamePatientsAndOnlyOnce()
    {
        var mine = (await Book(_patientId, 9, null)).Value;
        var theirs = (await Book(_otherPatientId, 10, null)).Value;
        var handler = new LinkFollowUpAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var wrong = await handler.Handle(new LinkFollowUpAppointmentCommand(_followUpId, theirs), CancellationToken.None);
        Assert.Equal("FollowUp.InvalidAppointment", wrong.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var linked = await handler.Handle(new LinkFollowUpAppointmentCommand(_followUpId, mine), CancellationToken.None);
        Assert.True(linked.IsSuccess, linked.IsFailure ? linked.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = FollowUp.Create(_patientId, "Orthopedics", NextSunday);
        _fixture.DbContext.FollowUps.Add(second);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var twice = await handler.Handle(new LinkFollowUpAppointmentCommand(second.Id, mine), CancellationToken.None);
        Assert.Equal("FollowUp.AppointmentTaken", twice.FirstError.Code);
    }

    [Fact]
    public async Task AttendingTheAppointment_CompletesTheFollowUp()
    {
        var appointmentId = (await Book(_patientId, 9, _followUpId)).Value;
        var visit = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main", Now);
        _fixture.DbContext.Encounters.Add(visit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var completed = await new CompleteAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CompleteAppointmentCommand(appointmentId, visit.Id), CancellationToken.None);
        Assert.True(completed.IsSuccess, completed.IsFailure ? completed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(FollowUpStatus.Completed, Stored().Status);
        Assert.NotNull(Stored().CompletedAt);
    }

    [Fact]
    public async Task ACancelledOrMissedAppointment_PutsTheFollowUpBackToPlanned()
    {
        var appointmentId = (await Book(_patientId, 9, _followUpId)).Value;
        var catalogId = _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == "reason-appointment-cancellation").Id;
        var reasonId = _fixture.DbContext.ClinicalCatalogItems.First(i => i.CatalogId == catalogId).Id;

        var cancelled = await new CancelAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelAppointmentCommand(appointmentId, reasonId), CancellationToken.None);
        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(FollowUpStatus.Planned, Stored().Status);
        Assert.Null(Stored().AppointmentId);

        // Rebooked, then missed: planned again.
        var rebooked = (await Book(_patientId, 10, _followUpId)).Value;
        _clock.UtcNow = Local(NextSunday, 11);
        var missed = await new MarkAppointmentNoShowCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new MarkAppointmentNoShowCommand(rebooked), CancellationToken.None);
        Assert.True(missed.IsSuccess, missed.IsFailure ? missed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(FollowUpStatus.Planned, Stored().Status);
    }
}
