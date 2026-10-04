using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicScheduleAndAppointmentTests
{
    // Sunday 4 October 2026: Palestine is on summer time (UTC+3) until the end of October.
    private static readonly DateOnly Sunday = new(2026, 10, 4);

    private static ClinicSchedule SundayMorning(int slotMinutes = 20, TimeOnly? end = null) =>
        ClinicSchedule.Create(Guid.NewGuid(), Guid.NewGuid(), "Orthopedics", DayOfWeek.Sunday,
            new TimeOnly(8, 0), end ?? new TimeOnly(10, 0), slotMinutes);

    [Fact]
    public void SlotsOn_SplitsTheSessionInLocalClinicTime()
    {
        var slots = SundayMorning().SlotsOn(Sunday);

        Assert.Equal(6, slots.Count);
        Assert.Equal(new DateTimeOffset(2026, 10, 4, 8, 0, 0, TimeSpan.FromHours(3)), slots[0].Start);
        Assert.Equal(new DateTimeOffset(2026, 10, 4, 5, 0, 0, TimeSpan.Zero), slots[0].Start.ToUniversalTime());
        Assert.Equal(new DateTimeOffset(2026, 10, 4, 9, 40, 0, TimeSpan.FromHours(3)), slots[^1].Start);
        Assert.Equal(new DateTimeOffset(2026, 10, 4, 10, 0, 0, TimeSpan.FromHours(3)), slots[^1].End);
    }

    [Fact]
    public void SlotsOn_DropsAFinalPartialSlot()
    {
        var slots = SundayMorning(slotMinutes: 20, end: new TimeOnly(8, 50)).SlotsOn(Sunday);

        Assert.Equal(2, slots.Count);
    }

    [Fact]
    public void SlotsOn_IsEmpty_OnAnotherWeekday_OutsideItsDates_OrWhenInactive()
    {
        var schedule = SundayMorning();
        Assert.Empty(schedule.SlotsOn(Sunday.AddDays(1)));

        var dated = ClinicSchedule.Create(Guid.NewGuid(), Guid.NewGuid(), "Orthopedics", DayOfWeek.Sunday,
            new TimeOnly(8, 0), new TimeOnly(10, 0), 20, effectiveFrom: Sunday.AddDays(7));
        Assert.Empty(dated.SlotsOn(Sunday));
        Assert.NotEmpty(dated.SlotsOn(Sunday.AddDays(7)));

        schedule.Deactivate();
        Assert.Empty(schedule.SlotsOn(Sunday));
    }

    [Fact]
    public void Create_RefusesImpossibleHours()
    {
        Assert.Throws<ArgumentException>(() => SundayMorning(end: new TimeOnly(8, 0)));
        Assert.Throws<ArgumentException>(() => SundayMorning(slotMinutes: 30, end: new TimeOnly(8, 20)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SundayMorning(slotMinutes: 2));
        Assert.Throws<TimeZoneNotFoundException>(() => ClinicSchedule.Create(Guid.NewGuid(), Guid.NewGuid(), "Orthopedics",
            DayOfWeek.Sunday, new TimeOnly(8, 0), new TimeOnly(10, 0), 20, timeZoneId: "Mars/Olympus"));
    }

    [Fact]
    public void OverlapsHours_OnlyForTheSameDayAndIntersectingTimes()
    {
        var schedule = SundayMorning();

        Assert.True(schedule.OverlapsHours(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(11, 0)));
        Assert.False(schedule.OverlapsHours(DayOfWeek.Sunday, new TimeOnly(10, 0), new TimeOnly(11, 0)));
        Assert.False(schedule.OverlapsHours(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(11, 0)));
    }

    private static Appointment Booked(DateTimeOffset start) =>
        Appointment.Book(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Orthopedics", start, start.AddMinutes(15), Sunday);

    [Fact]
    public void Appointment_RunsTheFrontDeskLifecycle()
    {
        var start = new DateTimeOffset(2026, 10, 4, 6, 0, 0, TimeSpan.Zero);
        var appointment = Booked(start);
        Assert.Equal(AppointmentStatus.Booked, appointment.Status);
        Assert.True(appointment.HoldsSlot);

        appointment.CheckIn(start.AddMinutes(-10), queueNumber: 3);
        Assert.Equal(AppointmentStatus.CheckedIn, appointment.Status);
        Assert.Equal(3, appointment.QueueNumber);

        // Moving a patient who is already in the waiting room is not a reschedule.
        Assert.Throws<InvalidOperationException>(() => appointment.Reschedule(start.AddHours(1), start.AddHours(1).AddMinutes(15), Sunday, null));

        var encounterId = Guid.NewGuid();
        appointment.Complete(encounterId, start.AddMinutes(5));
        Assert.Equal(AppointmentStatus.Completed, appointment.Status);
        Assert.Equal(encounterId, appointment.EncounterId);

        Assert.Throws<InvalidOperationException>(() => appointment.Cancel(null, "Patient request", start));
    }

    [Fact]
    public void Appointment_NoShow_OnlyOnceItsTimeHasCome()
    {
        var start = new DateTimeOffset(2026, 10, 4, 6, 0, 0, TimeSpan.Zero);
        var appointment = Booked(start);

        Assert.Throws<InvalidOperationException>(() => appointment.MarkNoShow(start.AddMinutes(-1)));

        appointment.MarkNoShow(start.AddMinutes(20));
        Assert.Equal(AppointmentStatus.NoShow, appointment.Status);
        Assert.False(appointment.HoldsSlot);
    }

    [Fact]
    public void Appointment_Cancel_RequiresAReason_AndReleasesTheSlot()
    {
        var start = new DateTimeOffset(2026, 10, 4, 6, 0, 0, TimeSpan.Zero);
        var appointment = Booked(start);

        Assert.Throws<ArgumentException>(() => appointment.Cancel(null, " ", start));

        appointment.Cancel(Guid.NewGuid(), "Patient request", start.AddHours(-2));
        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
        Assert.False(appointment.HoldsSlot);
    }

    [Fact]
    public void Appointment_MustEndAfterItStarts()
    {
        var start = new DateTimeOffset(2026, 10, 4, 6, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() =>
            Appointment.Book(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Orthopedics", start, start, Sunday));
    }
}
