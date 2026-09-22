using GreenLand.Application.Features.Billing.Alerts;
using GreenLand.Application.Features.Billing.Notifications;
using GreenLand.Application.Features.Billing.Notifications.Commands.MarkMyNotificationsRead;
using GreenLand.Application.Features.Billing.Notifications.Commands.SetMyNotificationPreferences;
using GreenLand.Application.Features.Billing.Notifications.Queries.GetMyNotificationPreferences;
using GreenLand.Application.Features.Billing.Notifications.Queries.ListMyNotifications;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Notifications;

/// <summary>
/// Spec §100-101: the engine that tells people what needs attention, on the channels they chose. Everything but the final
/// hop of SMS, WhatsApp and push -- which needs a provider account -- is real here: who is told what, in which language,
/// how often, and what is recorded when a channel cannot deliver.
/// </summary>
public class BillingNotificationEngineTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeProvider(bool configured) : ISmsProvider, IWhatsAppProvider, IPushProvider
    {
        public bool IsConfigured => configured;

        public List<(string Recipient, string Title, string Body)> Sent { get; } = [];

        public bool Throw { get; set; }

        public Task SendAsync(string recipient, string title, string body, CancellationToken cancellationToken)
        {
            if (Throw)
                throw new InvalidOperationException("secret provider detail that must not leak");

            Sent.Add((recipient, title, body));
            return Task.CompletedTask;
        }
    }

    private sealed class UnconfiguredFake : ISmsProvider, IWhatsAppProvider, IPushProvider
    {
        public bool IsConfigured => false;

        public Task SendAsync(string recipient, string title, string body, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("must not be called");
    }

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly FakeEmailService _email = new();
    private FakeProvider? _configuredProvider;

    public BillingNotificationEngineTests()
    {
        _fixture.DbContext.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
    }

    public void Dispose() => _fixture.Dispose();

    private BillingNotificationSender Sender(bool providersConfigured)
    {
        _configuredProvider = new FakeProvider(providersConfigured);
        return providersConfigured
            ? new BillingNotificationSender(_email, _configuredProvider, _configuredProvider, _configuredProvider)
            : new BillingNotificationSender(_email, new UnconfiguredFake(), new UnconfiguredFake(), new UnconfiguredFake());
    }

    private BillingNotificationDispatcher Dispatcher(bool providersConfigured = false) =>
        new(_fixture.DbContext, new BillingAlertsBuilder(_fixture.DbContext), Sender(providersConfigured), _clock);

    private AppUser AddUser(string username, string? phone, params string[] permissions)
    {
        var user = AppUser.Create(username, "hash", PersonName.Create("Test", username), ContactInfo.Create($"{username}@test.local", phone));
        var role = Role.Create($"role-{username}", "test");

        foreach (var code in permissions)
        {
            var permission = _fixture.DbContext.Permissions.FirstOrDefault(p => p.Code == code);

            if (permission is null)
            {
                permission = Permission.Create(code, code);
                _fixture.DbContext.Permissions.Add(permission);
                _fixture.DbContext.SaveChanges();
            }

            role.AddPermission(permission);
        }

        user.AssignRole(role);
        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.SaveChanges();

        return user;
    }

    /// <summary>One overdue invoice, so the "Overdue sales invoices" alert exists.</summary>
    private void AddOverdueInvoice(decimal amount = 500m)
    {
        var customer = Customer.Create($"C{Guid.NewGuid():N}"[..8], "Acme", null, 0m, 30);
        _fixture.DbContext.Customers.Add(customer);
        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, Guid.NewGuid(), new DateOnly(2026, 6, 1), Guid.NewGuid(), Guid.NewGuid(), amount);
        invoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();
    }

    private Task<List<BillingNotification>> AllAsync() => _fixture.DbContext.BillingNotifications.AsNoTracking().ToListAsync();

    private static BillingAlertDto Alert(string type, int count = 3, decimal? amount = 1234.5m) =>
        new(type, BillingAlertSeverity.High, "t", "d", count, amount, []);

    // ------------------------------------------------------------------ templates

    [Fact]
    public void EveryAlertType_HasWording_InBothLanguages_WithNoPlaceholderLeftOver()
    {
        foreach (var type in BillingAlertsBuilder.PermissionForAlertType.Keys)
        {
            Assert.Contains(type, NotificationTemplates.AlertTypes);

            foreach (var language in new[] { "en", "ar" })
            {
                var text = NotificationTemplates.Render(Alert(type), language);

                Assert.False(string.IsNullOrWhiteSpace(text.Title), $"{type}/{language}");
                Assert.DoesNotContain("{", text.Body);
                Assert.Contains("3", text.Body);
            }
        }
    }

    [Fact]
    public void ArabicWording_IsArabic_AndEnglishIsEnglish_WithTheSameFigures()
    {
        var english = NotificationTemplates.Render(Alert(BillingAlertTypes.InvoiceOverdue), "en");
        var arabic = NotificationTemplates.Render(Alert(BillingAlertTypes.InvoiceOverdue), "ar");

        Assert.Equal("Overdue sales invoices", english.Title);
        Assert.Contains("1,234.50", english.Body);
        Assert.Matches("[؀-ۿ]", arabic.Title);
        Assert.Matches("[؀-ۿ]", arabic.Body);
        Assert.Contains("1,234.50", arabic.Body);
    }

    [Fact]
    public void AnAlertWithNoTemplate_FallsBackToItsOwnWords()
    {
        var alert = new BillingAlertDto("SomethingNew", BillingAlertSeverity.Medium, "New thing", "It happened.", 1, null, []);

        var text = NotificationTemplates.Render(alert, "ar");

        Assert.Equal(("New thing", "It happened."), (text.Title, text.Body));
    }

    [Fact]
    public void ANotificationIsShortEnoughForATextMessage()
    {
        foreach (var type in NotificationTemplates.AlertTypes)
            Assert.True(NotificationTemplates.Render(Alert(type, 999, 99_999_999.99m), "en").Body.Length <= 200, type);
    }

    // ------------------------------------------------------------------ the sender

    [Fact]
    public async Task InApp_IsAlwaysDelivered_AndEmailGoesToTheUsersAddress()
    {
        var user = AddUser("amal", "+15550001");
        var sender = Sender(providersConfigured: false);

        Assert.Equal(BillingNotificationStatus.Delivered, (await sender.SendAsync(BillingNotificationChannel.InApp, user, "t", "b", default)).Status);
        Assert.Equal(BillingNotificationStatus.Delivered, (await sender.SendAsync(BillingNotificationChannel.Email, user, "Title <b>", "Body & more", default)).Status);

        var sent = Assert.Single(_email.SentEmails);
        Assert.Equal("amal@test.local", sent.ToAddress);
        Assert.DoesNotContain("<b>", sent.HtmlBody);
        Assert.Contains("&amp;", sent.HtmlBody);
    }

    [Theory]
    [InlineData(BillingNotificationChannel.Sms)]
    [InlineData(BillingNotificationChannel.WhatsApp)]
    [InlineData(BillingNotificationChannel.Push)]
    public async Task WithoutAProvider_TheChannelSaysSo_AndSendsNothing(BillingNotificationChannel channel)
    {
        var user = AddUser("amal", "+15550001");
        var sender = Sender(providersConfigured: false);

        var outcome = await sender.SendAsync(channel, user, "t", "b", default);

        Assert.Equal(BillingNotificationStatus.NotConfigured, outcome.Status);
        Assert.Contains("provider", outcome.Detail);
        Assert.False(sender.IsAvailable(channel));
    }

    [Fact]
    public async Task WithAProvider_TextChannelsNeedAPhoneNumber_AndPushUsesTheUserId()
    {
        var withPhone = AddUser("amal", "+15550001");
        var withoutPhone = AddUser("omar", null);
        var sender = Sender(providersConfigured: true);

        Assert.Equal(BillingNotificationStatus.Delivered, (await sender.SendAsync(BillingNotificationChannel.Sms, withPhone, "t", "b", default)).Status);
        Assert.Equal(BillingNotificationStatus.NoAddress, (await sender.SendAsync(BillingNotificationChannel.WhatsApp, withoutPhone, "t", "b", default)).Status);
        Assert.Equal(BillingNotificationStatus.Delivered, (await sender.SendAsync(BillingNotificationChannel.Push, withoutPhone, "t", "b", default)).Status);

        Assert.Equal(["+15550001", withoutPhone.Id.ToString()], _configuredProvider!.Sent.Select(s => s.Recipient).ToArray());
    }

    [Fact]
    public async Task AProviderThatFails_IsRecordedAsFailed_WithoutLeakingItsMessage()
    {
        var user = AddUser("amal", "+15550001");
        var sender = Sender(providersConfigured: true);
        _configuredProvider!.Throw = true;

        var outcome = await sender.SendAsync(BillingNotificationChannel.Sms, user, "t", "b", default);

        Assert.Equal(BillingNotificationStatus.Failed, outcome.Status);
        Assert.DoesNotContain("secret provider detail", outcome.Detail);
        Assert.Contains("InvalidOperationException", outcome.Detail);
    }

    [Fact]
    public async Task AFailingMailServer_IsRecordedAsFailed_NotThrown()
    {
        var user = AddUser("amal", null);
        _email.ShouldThrow = true;

        var outcome = await Sender(false).SendAsync(BillingNotificationChannel.Email, user, "t", "b", default);

        Assert.Equal(BillingNotificationStatus.Failed, outcome.Status);
    }

    // ------------------------------------------------------------------ the engine

    [Fact]
    public async Task ByDefault_APersonWithTheRightPermissions_IsToldInApp_AndNowhereElse()
    {
        AddOverdueInvoice();
        var user = AddUser("amal", "+15550001", "billing:sales-invoices:read");

        var result = await Dispatcher().RunAsync();

        var notification = Assert.Single(await AllAsync());
        Assert.Equal((user.Id, BillingNotificationChannel.InApp, BillingAlertTypes.InvoiceOverdue), (notification.AppUserId, notification.Channel, notification.AlertType));
        Assert.Equal("Overdue sales invoices", notification.Title);
        Assert.Equal(BillingNotificationStatus.Delivered, notification.Status);
        Assert.False(notification.IsRead);
        Assert.Equal(new NotificationRunResult(1, 1, 1, 0, 0, 0), result);
        Assert.Empty(_email.SentEmails);
    }

    [Fact]
    public async Task ADeactivatedUser_AndAUserWithNoAlertPermissions_AreNotToldAnything()
    {
        AddOverdueInvoice();
        var inactive = AddUser("gone", null, "billing:sales-invoices:read");
        inactive.Deactivate();
        _fixture.DbContext.SaveChanges();
        AddUser("storekeeper", null, "inventory:items:read");

        var result = await Dispatcher().RunAsync();

        Assert.Empty(await AllAsync());
        Assert.Equal(0, result.UsersConsidered);
    }

    [Fact]
    public async Task EachPersonIsToldOnlyWhatTheirPermissionsLetThemSee()
    {
        AddOverdueInvoice();
        AddUser("seller", null, "billing:sales-invoices:read");
        AddUser("buyer", null, "billing:purchase-invoices:read");

        await Dispatcher().RunAsync();

        var only = Assert.Single(await AllAsync());
        Assert.Equal(BillingAlertTypes.InvoiceOverdue, only.AlertType);
    }

    [Fact]
    public async Task APersonIsToldOncePerDayPerChannel_ButAgainTheNextDayOnceTheyHaveReadIt()
    {
        AddOverdueInvoice();
        var user = AddUser("amal", null, "billing:sales-invoices:read");

        await Dispatcher().RunAsync();
        await Dispatcher().RunAsync();
        Assert.Single(await AllAsync());

        // Next day, but the first is still unread: the inbox does not pile up.
        _clock.UtcNow = Now.AddDays(1);
        await Dispatcher().RunAsync();
        Assert.Single(await AllAsync());

        // Read it, and the next day's alert is added.
        (await _fixture.DbContext.BillingNotifications.SingleAsync()).MarkRead(Now);
        await _fixture.DbContext.SaveChangesAsync();
        _clock.UtcNow = Now.AddDays(2);
        await Dispatcher().RunAsync();

        Assert.Equal(2, (await AllAsync()).Count);
        Assert.All(await AllAsync(), n => Assert.Equal(user.Id, n.AppUserId));
    }

    [Fact]
    public async Task AChosenChannel_IsUsed_AndAnUnchosenOneIsNot()
    {
        AddOverdueInvoice();
        var user = AddUser("amal", "+15550001", "billing:sales-invoices:read");
        _fixture.DbContext.BillingNotificationPreferences.AddRange(
            BillingNotificationPreference.Create(user.Id, BillingAlertTypes.InvoiceOverdue, BillingNotificationChannel.Email, true),
            BillingNotificationPreference.Create(user.Id, BillingAlertTypes.InvoiceOverdue, BillingNotificationChannel.Sms, true));
        _fixture.DbContext.SaveChanges();

        var result = await Dispatcher(providersConfigured: false).RunAsync();

        var byChannel = (await AllAsync()).ToDictionary(n => n.Channel, n => n.Status);
        Assert.Equal(BillingNotificationStatus.Delivered, byChannel[BillingNotificationChannel.InApp]);
        Assert.Equal(BillingNotificationStatus.Delivered, byChannel[BillingNotificationChannel.Email]);
        Assert.Equal(BillingNotificationStatus.NotConfigured, byChannel[BillingNotificationChannel.Sms]);
        Assert.False(byChannel.ContainsKey(BillingNotificationChannel.WhatsApp));
        Assert.Equal(1, result.NotConfigured);
        Assert.Single(_email.SentEmails);
    }

    [Fact]
    public async Task InAppCanBeSwitchedOff_AndAChannelThatCannotDeliver_LeavesARecordNotAGap()
    {
        AddOverdueInvoice();
        var noPhone = AddUser("omar", null, "billing:sales-invoices:read");
        _fixture.DbContext.BillingNotificationPreferences.AddRange(
            BillingNotificationPreference.Create(noPhone.Id, BillingAlertTypes.InvoiceOverdue, BillingNotificationChannel.InApp, false),
            BillingNotificationPreference.Create(noPhone.Id, BillingAlertTypes.InvoiceOverdue, BillingNotificationChannel.Sms, true));
        _fixture.DbContext.SaveChanges();

        var result = await Dispatcher(providersConfigured: true).RunAsync();

        var only = Assert.Single(await AllAsync());
        Assert.Equal((BillingNotificationChannel.Sms, BillingNotificationStatus.NoAddress), (only.Channel, only.Status));
        Assert.Contains("phone", only.StatusDetail);
        Assert.Equal(1, result.NoAddress);
    }

    [Fact]
    public async Task TheWording_FollowsThePersonsLanguage()
    {
        AddOverdueInvoice();
        var user = AddUser("amal", null, "billing:sales-invoices:read");
        _fixture.DbContext.BillingNotificationProfiles.Add(BillingNotificationProfile.Create(user.Id, "ar"));
        _fixture.DbContext.SaveChanges();

        await Dispatcher().RunAsync();

        Assert.Matches("[؀-ۿ]", Assert.Single(await AllAsync()).Title);
    }

    [Fact]
    public async Task WhenNothingNeedsAttention_NobodyIsToldAnything()
    {
        AddUser("amal", null, "billing:sales-invoices:read");

        var result = await Dispatcher().RunAsync();

        Assert.Empty(await AllAsync());
        Assert.Equal(new NotificationRunResult(1, 0, 0, 0, 0, 0), result);
    }

    // ------------------------------------------------------------------ the person's own controls

    private FakeCurrentUserService As(AppUser user, params string[] permissions) =>
        new() { UserId = user.Id, GrantedPermissions = permissions.ToHashSet() };

    [Fact]
    public async Task Preferences_ListOnlyTheAlertsThePersonCanSee_WithDefaults_AndChannelAvailability()
    {
        var user = AddUser("amal", null);
        var query = new GetMyNotificationPreferencesQueryHandler(
            _fixture.DbContext, As(user, "billing:purchase-invoices:read"), Sender(providersConfigured: false));

        var prefs = (await query.Handle(new GetMyNotificationPreferencesQuery(), default)).Value;

        Assert.Equal("en", prefs.Language);
        var alert = Assert.Single(prefs.Alerts);
        Assert.Equal(BillingAlertTypes.SupplierPaymentDue, alert.AlertType);
        Assert.True(alert.Enabled["InApp"]);
        Assert.False(alert.Enabled["Email"]);
        Assert.Equal(
            new[] { ("InApp", true), ("Email", true), ("Sms", false), ("WhatsApp", false), ("Push", false) },
            prefs.Channels.Select(c => (c.Channel, c.Available)).ToArray());
    }

    [Fact]
    public async Task SettingPreferences_StoresOnlyWhatDiffersFromTheDefault_AndUpdatesInPlace()
    {
        var user = AddUser("amal", null);
        var handler = new SetMyNotificationPreferencesCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, As(user));
        var type = BillingAlertTypes.ChequeDue;

        await handler.Handle(new SetMyNotificationPreferencesCommand(
            [new(type, BillingNotificationChannel.InApp, true), new(type, BillingNotificationChannel.Email, true), new(type, BillingNotificationChannel.Sms, false)], "ar"),
            default);

        var stored = await _fixture.DbContext.BillingNotificationPreferences.AsNoTracking().ToListAsync();
        Assert.Equal([BillingNotificationChannel.Email], stored.Select(p => p.Channel).ToArray());
        Assert.Equal("ar", (await _fixture.DbContext.BillingNotificationProfiles.AsNoTracking().SingleAsync()).Language);

        await handler.Handle(new SetMyNotificationPreferencesCommand([new(type, BillingNotificationChannel.Email, false)], "en"), default);

        Assert.False((await _fixture.DbContext.BillingNotificationPreferences.AsNoTracking().SingleAsync()).IsEnabled);
        Assert.Equal("en", (await _fixture.DbContext.BillingNotificationProfiles.AsNoTracking().SingleAsync()).Language);
    }

    [Fact]
    public async Task PreferencesForAnUnknownAlert_OrALanguageWeDoNotHave_AreRefused()
    {
        var user = AddUser("amal", null);
        var handler = new SetMyNotificationPreferencesCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, As(user));

        var unknown = await handler.Handle(
            new SetMyNotificationPreferencesCommand([new("Nope", BillingNotificationChannel.Email, true)], null), default);
        Assert.Equal("Notification.UnknownAlertType", unknown.FirstError.Code);

        var validator = new SetMyNotificationPreferencesCommandValidator();
        Assert.False(validator.Validate(new SetMyNotificationPreferencesCommand([], "fr")).IsValid);
        Assert.True(validator.Validate(new SetMyNotificationPreferencesCommand([], "ar")).IsValid);
    }

    [Fact]
    public async Task ThePersonCanOnlyChangeTheirOwnPreferences()
    {
        var amal = AddUser("amal", null);
        var omar = AddUser("omar", null);
        var type = BillingAlertTypes.ChequeDue;

        await new SetMyNotificationPreferencesCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, As(amal))
            .Handle(new SetMyNotificationPreferencesCommand([new(type, BillingNotificationChannel.Email, true)], null), default);

        Assert.All(await _fixture.DbContext.BillingNotificationPreferences.AsNoTracking().ToListAsync(), p => Assert.Equal(amal.Id, p.AppUserId));
        Assert.DoesNotContain(await _fixture.DbContext.BillingNotificationPreferences.AsNoTracking().ToListAsync(), p => p.AppUserId == omar.Id);
    }

    [Fact]
    public async Task TheInbox_IsMineAlone_NewestFirst_WithAnUnreadCount_AndReadingIsMineAlone()
    {
        AddOverdueInvoice();
        var amal = AddUser("amal", null, "billing:sales-invoices:read", "billing:purchase-invoices:read");
        var omar = AddUser("omar", null, "billing:sales-invoices:read");
        await Dispatcher().RunAsync();

        var list = new ListMyNotificationsQueryHandler(_fixture.DbContext, As(amal));
        var mine = (await list.Handle(new ListMyNotificationsQuery(), default)).Value;
        Assert.Equal(1, mine.Unread);
        Assert.All(mine.Items, i => Assert.Equal("InApp", i.Channel));

        var omarsId = (await _fixture.DbContext.BillingNotifications.AsNoTracking().SingleAsync(n => n.AppUserId == omar.Id)).Id;
        var read = new MarkMyNotificationsReadCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, As(amal), _clock);

        var others = await read.Handle(new MarkMyNotificationsReadCommand(omarsId), default);
        Assert.Equal("Notification.NotFound", others.FirstError.Code);
        Assert.False((await _fixture.DbContext.BillingNotifications.AsNoTracking().SingleAsync(n => n.Id == omarsId)).IsRead);

        Assert.True((await read.Handle(new MarkMyNotificationsReadCommand(null), default)).IsSuccess);
        Assert.Equal(0, (await list.Handle(new ListMyNotificationsQuery(), default)).Value.Unread);
        Assert.False((await _fixture.DbContext.BillingNotifications.AsNoTracking().SingleAsync(n => n.Id == omarsId)).IsRead);
    }

    [Fact]
    public async Task OtherChannelsAreOnlyListedWhenAskedFor()
    {
        AddOverdueInvoice();
        var user = AddUser("amal", "+1555", "billing:sales-invoices:read");
        _fixture.DbContext.BillingNotificationPreferences.Add(
            BillingNotificationPreference.Create(user.Id, BillingAlertTypes.InvoiceOverdue, BillingNotificationChannel.Email, true));
        _fixture.DbContext.SaveChanges();
        await Dispatcher().RunAsync();
        var list = new ListMyNotificationsQueryHandler(_fixture.DbContext, As(user));

        Assert.Single((await list.Handle(new ListMyNotificationsQuery(), default)).Value.Items);
        Assert.Equal(2, (await list.Handle(new ListMyNotificationsQuery(IncludeOtherChannels: true), default)).Value.Items.Count);
    }
}
