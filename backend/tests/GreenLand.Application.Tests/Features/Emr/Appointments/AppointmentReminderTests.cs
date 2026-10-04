using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.Notifications;
using GreenLand.Application.Features.Emr.Appointments.Queries;
using GreenLand.Application.Features.Emr.Appointments.Reminders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.Appointments;

public class AppointmentReminderTests : IDisposable
{
    private sealed class FakeSms : ISmsProvider
    {
        public bool IsConfigured { get; set; } = true;

        public bool Fail { get; set; }

        public List<(string To, string Body)> Sent { get; } = [];

        public Task SendAsync(string recipient, string title, string body, CancellationToken cancellationToken)
        {
            if (Fail)
                throw new HttpRequestException("gateway down");

            Sent.Add((recipient, body));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEmailStatus(bool configured) : IEmailDeliveryStatus
    {
        public bool IsConfigured => configured;
    }

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeSms _sms = new();
    private readonly FakeEmailService _email = new();
    private readonly MutableDateTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly Guid _providerId;
    private readonly Guid _patientId;
    private readonly Guid _orthoId;

    public AppointmentReminderTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var provider = AppUser.Create("dr.ahmad", "hash", PersonName.Create("Ahmad", "Hassan"), ContactInfo.Create("ahmad@example.com"));
        var patient = Patient.Create(
            PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male, phoneNumber: "059 123 4567");
        db.AppUsers.Add(provider);
        db.Patients.Add(patient);
        db.SaveChanges();

        _providerId = provider.Id;
        _patientId = patient.Id;
        var catalogId = db.ClinicalCatalogs.Single(c => c.Code == "department").Id;
        _orthoId = db.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "ORTHO").Id;
        db.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private AppointmentReminderSender Sender(bool emailConfigured = true) => new(_email, new FakeEmailStatus(emailConfigured), _sms);

    /// <summary>Books directly (the booking rules have their own tests) and returns when it was recorded.</summary>
    private (Guid Id, DateTimeOffset BookedAt) Booked(TimeSpan startsAfterBooking)
    {
        var db = _fixture.DbContext;
        var probe = DateTimeOffset.UtcNow;
        var start = probe + startsAfterBooking;
        var appointment = Appointment.Book(_patientId, _providerId, _orthoId, "Orthopedics", start, start.AddMinutes(15),
            GreenLand.Application.Features.Emr.Appointments.ClinicClock.LocalDate(start));
        db.Appointments.Add(appointment);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        var saved = db.Appointments.Single(a => a.Id == appointment.Id);
        return (appointment.Id, saved.UpdatedAt ?? saved.CreatedAt);
    }

    private async Task Enable(Action<AppointmentReminderSettings>? tweak = null, bool sms = true, bool email = true, bool quiet = false)
    {
        var d = AppointmentReminderSettings.CreateDefault();
        await new UpdateAppointmentReminderSettingsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new UpdateAppointmentReminderSettingsCommand(
                true, sms, email, d.SendConfirmation, d.SendDayBefore, d.DayBeforeHours, d.SendSameDay, d.SameDayHours,
                quiet ? new TimeOnly(0, 0) : new TimeOnly(23, 59), quiet ? new TimeOnly(23, 59) : new TimeOnly(23, 59),
                d.HospitalNameAr, d.HospitalNameEn, d.ConfirmationTemplateAr, d.ConfirmationTemplateEn,
                d.ReminderTemplateAr, d.ReminderTemplateEn),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<GreenLand.Application.Common.Models.Result<int>> Sweep(bool emailConfigured = true) =>
        new SendDueAppointmentRemindersCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, Sender(emailConfigured))
            .Handle(new SendDueAppointmentRemindersCommand(), CancellationToken.None);

    // --- pure rules ---------------------------------------------------------------------------------

    [Theory]
    [InlineData("+970 59 123 4567", "970591234567")]
    [InlineData("0591234567", "970591234567")]
    [InlineData("00972 56 765 4321", "972567654321")]
    [InlineData("12-34", null)]
    [InlineData(null, null)]
    public void PhoneNumbers_BecomeInternationalDigits(string? phone, string? expected) =>
        Assert.Equal(expected, PhoneNumbers.ToInternationalDigits(phone));

    private static ReminderTarget Target(DateTimeOffset start, DateTimeOffset changed, bool english = false) => new(
        Guid.NewGuid(), Guid.NewGuid(), AppointmentStatus.Booked, start, changed, "Omar Khalil", "عمر خليل", "0591234567", null,
        english, "Ahmad Hassan", "Orthopedics", "العظام");

    [Fact]
    public void Composer_WritesArabicByDefault_InClinicTime_AndEnglishWhenPreferred()
    {
        var settings = AppointmentReminderSettings.CreateDefault();
        // Monday 5 October 2026, 09:30 in Palestine (UTC+3).
        var start = new DateTimeOffset(2026, 10, 5, 6, 30, 0, TimeSpan.Zero);

        var arabic = ReminderComposer.Compose(settings, AppointmentReminderKind.DayBefore, Target(start, start));
        Assert.Contains("عمر خليل", arabic);
        Assert.Contains("العظام", arabic);
        Assert.Contains("الإثنين 05/10/2026", arabic);
        Assert.Contains("09:30", arabic);
        Assert.Contains("مستشفى الرحمة", arabic);

        var english = ReminderComposer.Compose(settings, AppointmentReminderKind.Confirmation, Target(start, start, english: true));
        Assert.StartsWith("Hello Omar Khalil", english);
        Assert.Contains("Monday 05/10/2026 at 09:30", english);
        Assert.DoesNotContain("{", english);
    }

    [Fact]
    public void Planner_ConfirmsFreshBookings_ThenRemindsDayBefore_ThenSameDay()
    {
        var settings = AppointmentReminderSettings.CreateDefault(); // 24h and 3h
        var start = new DateTimeOffset(2026, 10, 10, 9, 0, 0, TimeSpan.Zero);
        var booked = start.AddDays(-5);
        var target = Target(start, booked);
        var none = Array.Empty<ReminderLogEntry>();

        Assert.Equal(AppointmentReminderKind.Confirmation, ReminderPlanner.DueKind(settings, target, none, booked.AddMinutes(5)));
        Assert.Null(ReminderPlanner.DueKind(settings, target, none, booked.AddHours(3)));            // too late to confirm, too early to remind
        Assert.Equal(AppointmentReminderKind.DayBefore, ReminderPlanner.DueKind(settings, target, none, start.AddHours(-20)));
        Assert.Equal(AppointmentReminderKind.SameDay, ReminderPlanner.DueKind(settings, target, none, start.AddHours(-2)));
        Assert.Null(ReminderPlanner.DueKind(settings, target, none, start.AddMinutes(-10)));         // inside the minimum notice
    }

    [Fact]
    public void Planner_SkipsAReminder_TheConfirmationAlreadyCovered_AndDoesNotRetryDeadEnds()
    {
        var settings = AppointmentReminderSettings.CreateDefault();
        var start = new DateTimeOffset(2026, 10, 10, 9, 0, 0, TimeSpan.Zero);
        var target = Target(start, start.AddHours(-10));

        // Booked ten hours before: the confirmation went out inside the day-before window.
        var confirmed = new[] { new ReminderLogEntry(AppointmentReminderKind.Confirmation, AppointmentReminderChannel.Sms, start, AppointmentReminderStatus.Sent, start.AddHours(-10)) };
        Assert.Null(ReminderPlanner.DueKind(settings, target, confirmed, start.AddHours(-8)));
        Assert.Equal(AppointmentReminderKind.SameDay, ReminderPlanner.DueKind(settings, target, confirmed, start.AddHours(-2)));

        var noPhone = new[] { new ReminderLogEntry(AppointmentReminderKind.SameDay, AppointmentReminderChannel.Sms, start, AppointmentReminderStatus.NoAddress, start.AddHours(-3)) };
        Assert.Null(ReminderPlanner.DueKind(settings, target, noPhone, start.AddHours(-2)));

        var failedOnce = new[] { new ReminderLogEntry(AppointmentReminderKind.SameDay, AppointmentReminderChannel.Sms, start, AppointmentReminderStatus.Failed, start.AddHours(-3)) };
        Assert.Equal(AppointmentReminderKind.SameDay, ReminderPlanner.DueKind(settings, target, failedOnce, start.AddHours(-2)));
        Assert.True(ReminderPlanner.ChannelOpen(failedOnce, AppointmentReminderKind.SameDay, AppointmentReminderChannel.Sms, start));

        // A moved appointment is reminded afresh: the log is for the old time.
        var moved = Target(start.AddDays(1), start.AddDays(-3));
        Assert.Equal(AppointmentReminderKind.SameDay, ReminderPlanner.DueKind(settings, moved, noPhone, start.AddDays(1).AddHours(-2)));
    }

    [Fact]
    public void Settings_QuietHours_RunPastMidnight()
    {
        var settings = AppointmentReminderSettings.CreateDefault(); // 21:00 - 08:00
        Assert.True(settings.IsQuiet(new TimeOnly(23, 30)));
        Assert.True(settings.IsQuiet(new TimeOnly(6, 0)));
        Assert.False(settings.IsQuiet(new TimeOnly(8, 0)));
        Assert.False(settings.IsQuiet(new TimeOnly(14, 0)));
    }

    // --- the sweep ----------------------------------------------------------------------------------

    [Fact]
    public async Task Sweep_DoesNothing_UntilRemindersAreSwitchedOn()
    {
        var (_, bookedAt) = Booked(TimeSpan.FromHours(20));
        _clock.UtcNow = bookedAt.AddHours(3);

        Assert.Equal(0, (await Sweep()).Value);
        Assert.Empty(_sms.Sent);
        Assert.Empty(_fixture.DbContext.AppointmentReminders);
    }

    [Fact]
    public async Task Sweep_SendsTheDayBeforeReminder_Once_AndLogsAMissingEmail()
    {
        await Enable();
        var (id, bookedAt) = Booked(TimeSpan.FromHours(23));
        _clock.UtcNow = bookedAt.AddHours(2.5); // past the confirmation window, inside the 24h window

        Assert.Equal(2, (await Sweep()).Value);
        var (to, body) = Assert.Single(_sms.Sent);
        Assert.Equal("970591234567", to);
        Assert.Contains("تذكير", body);

        var log = _fixture.DbContext.AppointmentReminders.Where(r => r.AppointmentId == id).ToList();
        Assert.Contains(log, r => r.Channel == AppointmentReminderChannel.Sms && r.Status == AppointmentReminderStatus.Sent && r.Kind == AppointmentReminderKind.DayBefore);
        Assert.Contains(log, r => r.Channel == AppointmentReminderChannel.Email && r.Status == AppointmentReminderStatus.NoAddress);

        // The next pass finds nothing new to say.
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(0, (await Sweep()).Value);
        Assert.Single(_sms.Sent);
    }

    [Fact]
    public async Task Sweep_ConfirmsANewBooking_AndKeepsQuietHours()
    {
        await Enable(quiet: true);
        var (_, bookedAt) = Booked(TimeSpan.FromDays(3));
        _clock.UtcNow = bookedAt.AddMinutes(5);

        Assert.Equal(0, (await Sweep()).Value);

        await Enable();
        Assert.Equal(1, (await Sweep(emailConfigured: false)).Value);
        Assert.Contains("تم تأكيد موعدك", Assert.Single(_sms.Sent).Body);
    }

    [Fact]
    public async Task Sweep_RecordsAGatewayFailure_AndRetriesItNextPass()
    {
        await Enable();
        var (id, bookedAt) = Booked(TimeSpan.FromHours(23));
        _clock.UtcNow = bookedAt.AddHours(2.5);
        _sms.Fail = true;

        await Sweep(emailConfigured: false);
        Assert.Equal(AppointmentReminderStatus.Failed, _fixture.DbContext.AppointmentReminders.Single(r => r.AppointmentId == id).Status);

        _sms.Fail = false;
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1, (await Sweep(emailConfigured: false)).Value);
        Assert.Single(_sms.Sent);
    }

    // --- by hand ------------------------------------------------------------------------------------

    [Fact]
    public async Task WhatsApp_PreparesAClickToChatLink_AndTheBoardShowsItWasSent()
    {
        var (id, bookedAt) = Booked(TimeSpan.FromDays(2));
        _clock.UtcNow = bookedAt;

        var prepared = await new PrepareWhatsAppReminderQueryHandler(_fixture.DbContext, _clock)
            .Handle(new PrepareWhatsAppReminderQuery(id), CancellationToken.None);
        Assert.True(prepared.IsSuccess, prepared.IsFailure ? prepared.FirstError.Message : null);
        Assert.StartsWith("https://wa.me/970591234567?text=", prepared.Value.Url);

        var recorded = await new RecordWhatsAppReminderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new RecordWhatsAppReminderCommand(id), CancellationToken.None);
        Assert.True(recorded.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();
        var day = _fixture.DbContext.Appointments.Single(a => a.Id == id).ClinicDate;
        var board = await new ListAppointmentsQueryHandler(_fixture.DbContext)
            .Handle(new ListAppointmentsQuery(day, day), CancellationToken.None);
        var last = Assert.Single(board.Value).LastReminder;
        Assert.NotNull(last);
        Assert.Equal("WhatsApp", last.Channel);
        Assert.Equal("Sent", last.Status);
    }

    [Fact]
    public async Task ManualSend_RefusesWithoutAGateway_AndForAPastAppointment()
    {
        var (id, bookedAt) = Booked(TimeSpan.FromHours(5));
        _sms.IsConfigured = false;
        _clock.UtcNow = bookedAt;

        var noGateway = await new SendAppointmentReminderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, Sender(emailConfigured: false))
            .Handle(new SendAppointmentReminderCommand(id), CancellationToken.None);
        Assert.Equal("AppointmentReminder.NoChannel", noGateway.FirstError.Code);

        _sms.IsConfigured = true;
        _clock.UtcNow = bookedAt.AddHours(6);
        var past = await new SendAppointmentReminderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, Sender())
            .Handle(new SendAppointmentReminderCommand(id), CancellationToken.None);
        Assert.Equal("AppointmentReminder.NotUpcoming", past.FirstError.Code);
    }

    [Fact]
    public void Settings_RejectASameDayReminderLaterThanTheDayBeforeOne()
    {
        var settings = AppointmentReminderSettings.CreateDefault();
        Assert.Throws<ArgumentException>(() => settings.Update(
            true, true, true, true, true, 6, true, 6, new TimeOnly(21, 0), new TimeOnly(8, 0),
            "أ", "A", "x", "x", "x", "x"));
    }
}
