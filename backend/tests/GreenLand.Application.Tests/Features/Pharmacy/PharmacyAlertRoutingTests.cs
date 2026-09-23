using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Pharmacy.Alerting;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Pharmacy alerts reach a person (spec §23, §39, HIS-057). As with the inventory tests this grew
/// from, every routing assertion is about a notification that exists afterwards -- "the event was
/// raised" is checked once, per aggregate, and proves only that the handler has something to route.
/// </summary>
public class PharmacyAlertRoutingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    private readonly Guid _managerRoleId;
    private readonly Guid _infectionControlRoleId;
    private readonly Guid _managerUserId;
    private readonly Guid _infectionControlUserId;
    private readonly Guid _alphaFacilityId;
    private readonly Guid _alphaLocationId;

    public PharmacyAlertRoutingTests()
    {
        var manager = Role.Create(InventoryAlertRuleSeeder.PharmacyRecipientRoleName, "Owns pharmacy governance.");
        var infectionControl = Role.Create(InventoryAlertRuleSeeder.InfectionControlRoleName, "Stewardship.");
        _fixture.DbContext.Roles.AddRange(manager, infectionControl);

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var alpha = Facility.Create(organization.Id, "ALPHA", "Alpha Hospital", FacilityType.Hospital);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(alpha);
        _fixture.DbContext.SaveChanges();

        var managerUser = AppUser.Create("pharm-mgr", "hash", PersonName.Create("Mo", "Manager"), ContactInfo.Create("mgr@greenland.local"));
        managerUser.AssignRole(manager);
        var icUser = AppUser.Create("ic", "hash", PersonName.Create("Ida", "Control"), ContactInfo.Create("ic@greenland.local"));
        icUser.AssignRole(infectionControl);
        _fixture.DbContext.AppUsers.AddRange(managerUser, icUser);

        var warehouse = Warehouse.Create("PH-ALPHA", "Alpha Pharmacy Store", facilityId: alpha.Id);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        var location = PharmacyLocation.Create("ALPHA-IPD", "Alpha Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _managerRoleId = manager.Id;
        _infectionControlRoleId = infectionControl.Id;
        _managerUserId = managerUser.Id;
        _infectionControlUserId = icUser.Id;
        _alphaFacilityId = alpha.Id;
        _alphaLocationId = location.Id;
    }

    private AlertEventToNotificationHandler Handler() =>
        new(_fixture.DbContext,
            new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<AlertEventToNotificationHandler>.Instance);

    private void Rule(string eventType, Guid roleId, Guid? facilityId = null)
    {
        _fixture.DbContext.InventoryAlertRules.Add(InventoryAlertRule.Create(eventType, roleId, facilityId));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static IntegrationEventNotification Event(string eventType, Guid? facilityId = null, IReadOnlyDictionary<string, string>? payload = null) =>
        new(new IntegrationEvent(
            Guid.NewGuid(), eventType, 1, DateTimeOffset.UtcNow, "Pharmacy", Guid.NewGuid(), Guid.NewGuid(),
            payload ?? new Dictionary<string, string> { ["medicationConceptId"] = Guid.NewGuid().ToString() },
            FacilityId: facilityId));

    private Task<List<Domain.Entities.Workflow.WorkflowNotification>> NotificationsAsync() =>
        _fixture.DbContext.WorkflowNotifications.AsNoTracking().ToListAsync();

    // ---- Routing ------------------------------------------------------------------------------

    [Fact]
    public async Task RuleMatch_ARecallFollowUp_NotifiesTheRoleWithTheRecallDeepLink()
    {
        Rule(PharmacyEventTypes.RecallFollowUpCreated, _managerRoleId);
        var recallId = Guid.NewGuid();

        await Handler().Handle(
            Event(PharmacyEventTypes.RecallFollowUpCreated, payload: new Dictionary<string, string> { ["productRecallId"] = recallId.ToString() }),
            CancellationToken.None);

        var notification = Assert.Single(await NotificationsAsync());
        Assert.Equal(_managerUserId, notification.RecipientId);
        Assert.Equal(AlertEventToNotificationHandler.PharmacyCategory, notification.Category);
        Assert.Equal("Recall reached a patient: follow-up to record", notification.Title);
        Assert.Equal($"/pharmacy/recalls?recall={recallId}", notification.DeepLink);
    }

    [Fact]
    public async Task NoRule_ADeclaredShortage_NotifiesNobody()
    {
        await Handler().Handle(Event(PharmacyEventTypes.ShortageDeclared), CancellationToken.None);

        Assert.Empty(await NotificationsAsync());
    }

    [Fact]
    public async Task FacilityRule_ReplacesTheGroupWideOne_ForARestrictedAntimicrobial()
    {
        Rule(PharmacyEventTypes.RestrictedAntimicrobialRequested, _managerRoleId);
        Rule(PharmacyEventTypes.RestrictedAntimicrobialRequested, _infectionControlRoleId, _alphaFacilityId);

        await Handler().Handle(Event(PharmacyEventTypes.RestrictedAntimicrobialRequested, _alphaFacilityId), CancellationToken.None);

        var atAlpha = Assert.Single(await NotificationsAsync());
        Assert.Equal(_infectionControlUserId, atAlpha.RecipientId);

        // Elsewhere the group-wide rule still applies.
        await Handler().Handle(Event(PharmacyEventTypes.RestrictedAntimicrobialRequested), CancellationToken.None);

        var all = await NotificationsAsync();
        Assert.Equal(2, all.Count);
        Assert.Contains(all, n => n.RecipientId == _managerUserId);
    }

    // ---- The events exist to be routed ----------------------------------------------------------

    [Fact]
    public void Aggregates_RaiseTheAlertableEvents()
    {
        var followUp = RecallFollowUp.ForDispenseLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2m, Guid.NewGuid());
        Assert.Single(followUp.DomainEvents.OfType<RecallFollowUpCreatedDomainEvent>());

        var shortage = MedicationShortage.Declare(
            Guid.NewGuid(), ShortageSeverity.Critical, new DateOnly(2026, 6, 1), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        var declared = Assert.Single(shortage.DomainEvents.OfType<MedicationShortageDeclaredDomainEvent>());
        Assert.Equal("Critical", declared.Severity);

        var discrepancy = ControlledDrugDiscrepancy.Create("CDD-1", Guid.NewGuid(), _alphaLocationId, Guid.NewGuid(), -2m, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var opened = Assert.Single(discrepancy.DomainEvents.OfType<ControlledDrugDiscrepancyOpenedDomainEvent>());
        Assert.Equal(-2m, opened.Variance);

        var order = PharmacyOrder.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Meropenem 1 g", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow, Guid.NewGuid());
        order.RaiseRestrictedAntimicrobialRequested(AntimicrobialRestrictionLevel.Monitored);
        Assert.Empty(order.DomainEvents.OfType<RestrictedAntimicrobialRequestedDomainEvent>());
        order.RaiseRestrictedAntimicrobialRequested(AntimicrobialRestrictionLevel.Restricted);
        Assert.Single(order.DomainEvents.OfType<RestrictedAntimicrobialRequestedDomainEvent>());
    }

    [Fact]
    public async Task OutboxEnvelope_CarriesTheFacilityOfThePharmacyLocation()
    {
        var publisher = new RecordingIntegrationEventPublisher();
        var e = new RestrictedAntimicrobialRequestedDomainEvent(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Restricted", _alphaLocationId);

        var outbox = new DomainEventOutboxPublisher(
            publisher, new OutboxStaging(), [new PharmacyEnvelopeSource()], new NoOpPublisher(), _fixture.DbContext,
            new FakeDateTimeProvider(), new FakeCorrelationContext(), _currentUser);
        await new RestrictedAntimicrobialRequestedToOutboxHandler(outbox)
            .Handle(new DomainEventNotification<RestrictedAntimicrobialRequestedDomainEvent>(e), CancellationToken.None);

        var envelope = Assert.Single(publisher.Published);
        Assert.Equal(PharmacyEventTypes.RestrictedAntimicrobialRequested, envelope.EventType);
        Assert.Equal(_alphaFacilityId, envelope.FacilityId);
        Assert.Equal(e.PharmacyOrderId, envelope.AggregateId);
        Assert.Equal("Restricted", envelope.Payload["restrictionLevel"]);
    }

    // ---- Defaults and the indicator -------------------------------------------------------------

    [Fact]
    public async Task Seed_GivesPharmacyEventsToTheManager_AndTheStewardshipOnesToInfectionControlToo()
    {
        await InventoryAlertRuleSeeder.SeedAsync(_fixture.DbContext);
        await InventoryAlertRuleSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        var rules = await _fixture.DbContext.InventoryAlertRules.AsNoTracking().ToListAsync();

        // No Inventory Controller role here, so only the pharmacy half is seeded: 5 + 2 rules,
        // once. The fifth is HIS-120’s overdue first dose, which the seeder gives to the manager
        // role like every other pharmacy event — there is no on-duty roster to send it to.
        Assert.Equal(7, rules.Count);
        Assert.All(AlertCatalog.EventTypesFor(AlertModule.Pharmacy), e =>
            Assert.Contains(rules, r => r.EventType == e.EventType && r.RecipientRoleId == _managerRoleId && r.FacilityId == null));
        Assert.Contains(rules, r => r.EventType == PharmacyEventTypes.RestrictedAntimicrobialRequested && r.RecipientRoleId == _infectionControlRoleId);
        Assert.Contains(rules, r => r.EventType == PharmacyEventTypes.RecallFollowUpCreated && r.RecipientRoleId == _infectionControlRoleId);
        Assert.DoesNotContain(rules, r => r.EventType == PharmacyEventTypes.ShortageDeclared && r.RecipientRoleId == _infectionControlRoleId);
    }

    [Fact]
    public async Task Recipients_ReadTheSameRulesTheHandlerApplies_FacilityOverrideIncluded()
    {
        Rule(PharmacyEventTypes.RecallFollowUpCreated, _managerRoleId);
        Rule(PharmacyEventTypes.RecallFollowUpCreated, _infectionControlRoleId, _alphaFacilityId);

        var handler = new GetPharmacyAlertRecipientsQueryHandler(_fixture.DbContext);

        var groupWide = await handler.Handle(new GetPharmacyAlertRecipientsQuery(PharmacyEventTypes.RecallFollowUpCreated), CancellationToken.None);
        Assert.True(groupWide.IsSuccess);
        Assert.False(groupWide.Value.IsFacilityOverride);
        var managerRole = Assert.Single(groupWide.Value.Roles);
        Assert.Equal(InventoryAlertRuleSeeder.PharmacyRecipientRoleName, managerRole.RoleName);
        Assert.Equal(1, groupWide.Value.ActiveRecipientCount);

        var atAlpha = await handler.Handle(
            new GetPharmacyAlertRecipientsQuery(PharmacyEventTypes.RecallFollowUpCreated, _alphaLocationId), CancellationToken.None);
        Assert.True(atAlpha.IsSuccess);
        Assert.True(atAlpha.Value.IsFacilityOverride);
        Assert.Equal(_alphaFacilityId, atAlpha.Value.FacilityId);
        Assert.Equal(InventoryAlertRuleSeeder.InfectionControlRoleName, Assert.Single(atAlpha.Value.Roles).RoleName);

        var notPharmacy = await handler.Handle(new GetPharmacyAlertRecipientsQuery("Inventory.Stock.LowDetected.v1"), CancellationToken.None);
        Assert.True(notPharmacy.IsFailure);
    }

    public void Dispose() => _fixture.Dispose();
}
