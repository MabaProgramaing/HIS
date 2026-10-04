using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Notifications;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The notification centre (HIS-066): a category switched off in Settings → Notifications is not
/// written to by the alert handler while everyone else still is (the acceptance test), the inbox
/// and its badge are the caller's own and grouped by category, mark-all can be narrowed to one
/// category, and escalation cannot be muted.
/// </summary>
public class NotificationCentreTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private readonly Guid _roleId;
    private readonly Guid _keeperId;
    private readonly Guid _quietKeeperId;

    public NotificationCentreTests()
    {
        var role = Role.Create("Storekeeper", "Runs a store.");
        _fixture.DbContext.Roles.Add(role);
        _fixture.DbContext.SaveChanges();
        _roleId = role.Id;

        var keeper = AppUser.Create("keeper", "hash", PersonName.Create("Sam", "Keeper"), ContactInfo.Create("keeper@greenland.local"));
        keeper.AssignRole(role);
        var quiet = AppUser.Create("quiet", "hash", PersonName.Create("Quinn", "Quiet"), ContactInfo.Create("quiet@greenland.local"));
        quiet.AssignRole(role);
        _fixture.DbContext.AppUsers.AddRange(keeper, quiet);
        _fixture.DbContext.SaveChanges();
        _keeperId = keeper.Id;
        _quietKeeperId = quiet.Id;

        _fixture.DbContext.InventoryAlertRules.Add(InventoryAlertRule.Create(InventoryEventTypes.StockLowDetected, role.Id, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task AlertHandler_SkipsSomeoneWhoSwitchedTheCategoryOff_AndStillNotifiesTheRest()
    {
        _currentUser.UserId = _quietKeeperId;
        var saved = await new SetMyNotificationPreferencesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, RoutingSender())
            .Handle(new SetMyNotificationPreferencesCommand([new NotificationPreferenceInput(NotificationCategories.InventoryAlert, InAppEnabled: false, EmailEnabled: true)]), CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.FirstError.Message);
        Assert.False(saved.Value.Single(p => p.Category == NotificationCategories.InventoryAlert).InAppEnabled);
        _fixture.DbContext.ChangeTracker.Clear();

        await AlertHandler().Handle(Event(InventoryEventTypes.StockLowDetected), CancellationToken.None);

        var notifications = await _fixture.DbContext.WorkflowNotifications.AsNoTracking().ToListAsync();
        Assert.Equal(_keeperId, Assert.Single(notifications).RecipientId);
        Assert.Equal(NotificationCategories.InventoryAlert, notifications[0].Category);

        // Switching it back on: the next alert reaches both.
        var restored = await new SetMyNotificationPreferencesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, RoutingSender())
            .Handle(new SetMyNotificationPreferencesCommand([new NotificationPreferenceInput(NotificationCategories.InventoryAlert, true, true)]), CancellationToken.None);
        Assert.True(restored.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        await AlertHandler().Handle(Event(InventoryEventTypes.StockLowDetected), CancellationToken.None);
        Assert.Equal(3, await _fixture.DbContext.WorkflowNotifications.CountAsync());
        Assert.Equal(1, await _fixture.DbContext.WorkflowNotifications.CountAsync(n => n.RecipientId == _quietKeeperId));
    }

    [Fact]
    public async Task Preferences_ReadOnOnForEveryCategoryByDefault_AndEscalationIsLocked()
    {
        _currentUser.UserId = _keeperId;

        var preferences = (await new GetMyNotificationPreferencesQueryHandler(_fixture.DbContext, _currentUser)
            .Handle(new GetMyNotificationPreferencesQuery(), CancellationToken.None)).Value;

        Assert.Equal(NotificationCategories.All, preferences.Select(p => p.Category));
        Assert.All(preferences, p => Assert.True(p.InAppEnabled && p.EmailEnabled));
        Assert.True(preferences.Single(p => p.Category == WorkflowNotificationCategories.Escalation).Locked);

        var muted = await new SetMyNotificationPreferencesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, RoutingSender())
            .Handle(new SetMyNotificationPreferencesCommand([new NotificationPreferenceInput(WorkflowNotificationCategories.Escalation, false, true)]), CancellationToken.None);
        Assert.Equal("NotificationPreference.Locked", muted.FirstError.Code);
    }

    [Fact]
    public async Task TheBadgeCountsMine_GroupedByCategory_AndMarkAllCanBeNarrowedToOne()
    {
        _currentUser.UserId = _keeperId;
        Seed(_keeperId, NotificationCategories.InventoryAlert, "Low stock");
        Seed(_keeperId, NotificationCategories.InventoryAlert, "Expiring lot");
        Seed(_keeperId, WorkflowNotificationCategories.TaskAssigned, "Approve PO");
        Seed(_quietKeeperId, NotificationCategories.InventoryAlert, "Not mine");

        var badge = (await new GetMyNotificationBadgeQueryHandler(_fixture.DbContext, _currentUser)
            .Handle(new GetMyNotificationBadgeQuery(), CancellationToken.None)).Value;
        Assert.Equal(3, badge.Unread);
        Assert.Equal(2, badge.ByCategory.Single(c => c.Category == NotificationCategories.InventoryAlert).Unread);
        Assert.Equal(1, badge.ByCategory.Single(c => c.Category == WorkflowNotificationCategories.TaskAssigned).Unread);

        // The inbox listing itself is asserted in NotificationCentreInboxOrderingTests, against PostgreSQL:
        // the query orders by CreatedAt, and SQLite cannot translate a DateTimeOffset ORDER BY at all
        // (HIS-147). What stays here is everything that does not depend on that ordering.

        var read = await new MarkAllNotificationsReadCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkAllNotificationsReadCommand(NotificationCategories.InventoryAlert), CancellationToken.None);
        Assert.Equal(2, read.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        var after = (await new GetMyNotificationBadgeQueryHandler(_fixture.DbContext, _currentUser)
            .Handle(new GetMyNotificationBadgeQuery(), CancellationToken.None)).Value;
        Assert.Equal(1, after.Unread);
        Assert.Equal(1, await _fixture.DbContext.WorkflowNotifications.CountAsync(n => n.RecipientId == _quietKeeperId && n.ReadAt == null));
    }

    [Fact]
    public async Task MarkRead_OnSomeoneElsesNotification_IsNotFound()
    {
        _currentUser.UserId = _keeperId;
        var theirs = Seed(_quietKeeperId, NotificationCategories.PharmacyAlert, "Theirs");

        var result = await new MarkNotificationReadCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkNotificationReadCommand(theirs), CancellationToken.None);

        Assert.Equal("Notification.NotFound", result.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Null((await _fixture.DbContext.WorkflowNotifications.AsNoTracking().FirstAsync(n => n.Id == theirs)).ReadAt);
    }

    // ---- Helpers --------------------------------------------------------------------------------

    /// <summary>
    /// Adds one notification and returns its id.
    ///
    /// <para>
    /// <b>Two things used to be wrong here and both are gone.</b> It once took a <c>createdAt</c> and
    /// silently discarded it, so rows the test believed were minutes apart were microseconds apart and
    /// the newest-first assertion was really testing the random tail of a v7 GUID. It then span on a
    /// <c>Thread.Sleep(2)</c> so that each row landed in its own millisecond, which made the assertion
    /// pass by <b>avoiding</b> the case that mattered: notifications fanning out inside one
    /// millisecond, which is the production behaviour and the actual defect.
    /// </para>
    ///
    /// <para>
    /// Neither is needed now. The inbox orders by <c>CreatedAt</c> (HIS-147), and its ordering is
    /// asserted in <see cref="NotificationCentreInboxOrderingTests"/> against PostgreSQL, where the
    /// same-millisecond case is constructed deliberately rather than slept around. Nothing this test
    /// asserts depends on the order rows were written in, so it writes them as fast as it likes.
    /// </para>
    /// </summary>
    private Guid Seed(Guid recipientId, string category, string title)
    {
        var notification = WorkflowNotification.Create(recipientId, title, "body", category, deepLink: "/inventory/items");
        _fixture.DbContext.WorkflowNotifications.Add(notification);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return notification.Id;
    }

    private AlertEventToNotificationHandler AlertHandler() =>
        new(_fixture.DbContext,
            new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<AlertEventToNotificationHandler>.Instance);

    private static IntegrationEventNotification Event(string eventType) =>
        new(new IntegrationEvent(
            Guid.NewGuid(), eventType, 1, DateTimeOffset.UtcNow,
            "Item", Guid.NewGuid(), Guid.NewGuid(),
            new Dictionary<string, string> { ["quantityOnHand"] = "2", ["reorderPoint"] = "10" }));

    /// <summary>The set-preferences handler re-reads through the sender; route that one query to its handler.</summary>
    private ISender RoutingSender() => new SingleQuerySender(_fixture.DbContext, _currentUser);

    private sealed class SingleQuerySender(GreenLand.Application.Common.Interfaces.IApplicationDbContext db, GreenLand.Application.Common.Interfaces.ICurrentUserService user) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            request is GetMyNotificationPreferencesQuery q
                ? (TResponse)(object)await new GetMyNotificationPreferencesQueryHandler(db, user).Handle(q, cancellationToken)
                : throw new NotSupportedException(request.GetType().Name);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    public void Dispose() => _fixture.Dispose();
}
