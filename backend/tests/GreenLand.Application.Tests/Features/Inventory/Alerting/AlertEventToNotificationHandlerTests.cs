using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Inventory.Alerting;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Alerting;

/// <summary>
/// Whether anything actually reacts to an inventory event.
///
/// Every assertion here is about a notification that exists afterwards, never about an event having
/// been raised. That distinction is the whole point: all forty-odd inventory events were already
/// being raised, enveloped and written to the outbox before any of this, and not one of them reached
/// a person. "The event fired" was true throughout and proved nothing.
/// </summary>
public class AlertEventToNotificationHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private readonly Guid _storekeeperRoleId;
    private readonly Guid _activeUserId;
    private readonly Guid _facility = Guid.NewGuid();

    public AlertEventToNotificationHandlerTests()
    {
        var role = Role.Create("Storekeeper", "Runs a store.");
        _fixture.DbContext.Roles.Add(role);
        _fixture.DbContext.SaveChanges();

        _storekeeperRoleId = role.Id;

        var active = AppUser.Create("keeper", "hash", PersonName.Create("Sam", "Keeper"), ContactInfo.Create("keeper@greenland.local"));
        active.AssignRole(role);

        var inactive = AppUser.Create("former", "hash", PersonName.Create("Pat", "Former"), ContactInfo.Create("former@greenland.local"));
        inactive.AssignRole(role);
        inactive.Deactivate();

        _fixture.DbContext.AppUsers.AddRange(active, inactive);
        _fixture.DbContext.SaveChanges();

        _activeUserId = active.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private AlertEventToNotificationHandler CreateHandler() =>
        new(_fixture.DbContext,
            new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<AlertEventToNotificationHandler>.Instance);

    private void Rule(string eventType, Guid? facilityId = null, Guid? roleId = null)
    {
        _fixture.DbContext.InventoryAlertRules.Add(
            InventoryAlertRule.Create(eventType, roleId ?? _storekeeperRoleId, facilityId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static IntegrationEventNotification Event(
        string eventType, Guid? facilityId = null, Guid? eventId = null) =>
        new(new IntegrationEvent(
            eventId ?? Guid.NewGuid(), eventType, 1, DateTimeOffset.UtcNow,
            "Item", Guid.NewGuid(), Guid.NewGuid(),
            new Dictionary<string, string> { ["quantityOnHand"] = "2", ["reorderPoint"] = "10" },
            FacilityId: facilityId));

    private Task<List<Domain.Entities.Workflow.WorkflowNotification>> NotificationsAsync() =>
        _fixture.DbContext.WorkflowNotifications.AsNoTracking().ToListAsync();

    [Fact]
    public async Task WithAMatchingRule_NotifiesEveryActiveHolderOfTheRole()
    {
        Rule(InventoryEventTypes.StockLowDetected);

        await CreateHandler().Handle(Event(InventoryEventTypes.StockLowDetected), CancellationToken.None);

        var notification = Assert.Single(await NotificationsAsync());

        Assert.Equal(_activeUserId, notification.RecipientId);
        Assert.Equal("Stock below its reorder point", notification.Title);
        Assert.Equal(AlertEventToNotificationHandler.InventoryCategory, notification.Category);
        Assert.Equal("/inventory/warehouse-shortages", notification.DeepLink);
    }

    /// <summary>
    /// The state this replaces. Before there was any rule at all, this is what every one of the forty
    /// events did — which is why "the event was raised" was never worth asserting.
    /// </summary>
    [Fact]
    public async Task WithNoRule_NotifiesNobodyAndDoesNotThrow()
    {
        await CreateHandler().Handle(Event(InventoryEventTypes.StockLowDetected), CancellationToken.None);

        Assert.Empty(await NotificationsAsync());
    }

    [Fact]
    public async Task RedeliveredEvent_DoesNotNotifyTwice()
    {
        Rule(InventoryEventTypes.StockLowDetected);

        var eventId = Guid.NewGuid();
        var handler = CreateHandler();

        await handler.Handle(Event(InventoryEventTypes.StockLowDetected, eventId: eventId), CancellationToken.None);
        await handler.Handle(Event(InventoryEventTypes.StockLowDetected, eventId: eventId), CancellationToken.None);

        Assert.Single(await NotificationsAsync());
    }

    /// <summary>
    /// A facility that has said who to tell overrides the group default rather than adding to it, so
    /// one event does not notify both the site and head office.
    /// </summary>
    [Fact]
    public async Task AFacilityRule_ReplacesTheGroupWideOneRatherThanAddingToIt()
    {
        var siteRole = Role.Create("Site storekeeper", "Runs one site's store.");
        _fixture.DbContext.Roles.Add(siteRole);

        var siteUser = AppUser.Create("site", "hash", PersonName.Create("Site", "Keeper"), ContactInfo.Create("site@greenland.local"));
        siteUser.AssignRole(siteRole);
        _fixture.DbContext.AppUsers.Add(siteUser);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        Rule(InventoryEventTypes.StockLowDetected);
        Rule(InventoryEventTypes.StockLowDetected, _facility, siteRole.Id);

        await CreateHandler().Handle(
            Event(InventoryEventTypes.StockLowDetected, _facility), CancellationToken.None);

        var notification = Assert.Single(await NotificationsAsync());
        Assert.Equal(siteUser.Id, notification.RecipientId);
    }

    /// <summary>
    /// Most inventory events exist to carry a fact to another system. Notifying a person about each
    /// would produce a stream nobody reads, which is the same as no alerts but noisier.
    /// </summary>
    [Fact]
    public async Task AnEventNobodyNeedsToActOn_IsNotAnAlert()
    {
        Rule(InventoryEventTypes.PurchaseOrderApproved);

        await CreateHandler().Handle(Event(InventoryEventTypes.PurchaseOrderApproved), CancellationToken.None);

        Assert.Empty(await NotificationsAsync());
    }

    public void Dispose() => _fixture.Dispose();
}
