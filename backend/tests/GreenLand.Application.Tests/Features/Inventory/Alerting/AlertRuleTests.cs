using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Inventory.Alerting;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Alerting;

/// <summary>
/// The rules that make an inventory alert reach somebody: an administrator can create one per
/// (event, facility, role), switch it off and delete it; a facility-bound reader sees their own and
/// the group-wide ones; a fresh install starts with a default per alertable event.
/// </summary>
public class AlertRuleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserFacilityScopeResolver _scope = new();

    private readonly Guid _controllerRoleId;
    private readonly Guid _storekeeperRoleId;
    private readonly Guid _alphaId;
    private readonly Guid _betaId;

    public AlertRuleTests()
    {
        var controller = Role.Create(InventoryAlertRuleSeeder.DefaultRecipientRoleName, "Owns stock integrity.");
        var storekeeper = Role.Create("Storekeeper", "Runs a store.");
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var alpha = Facility.Create(organization.Id, "ALPHA", "Alpha Hospital", FacilityType.Hospital);
        var beta = Facility.Create(organization.Id, "BETA", "Beta Hospital", FacilityType.Hospital);

        _fixture.DbContext.Roles.AddRange(controller, storekeeper);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.AddRange(alpha, beta);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _controllerRoleId = controller.Id;
        _storekeeperRoleId = storekeeper.Id;
        _alphaId = alpha.Id;
        _betaId = beta.Id;
    }

    private CreateAlertRuleCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private async Task<Guid> CreateAsync(string eventType, Guid roleId, Guid? facilityId = null)
    {
        var result = await CreateHandler().Handle(new CreateAlertRuleCommand(eventType, roleId, facilityId), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private async Task<Result<IReadOnlyList<InventoryAlertRuleDto>>> ListAsync(Guid? restrictedTo)
    {
        _scope.RestrictedFacilityId = restrictedTo;
        var query = new ListAlertRulesQuery();
        var behavior = new FacilityScopeBehavior<ListAlertRulesQuery, Result<IReadOnlyList<InventoryAlertRuleDto>>>(_scope);
        var handler = new ListAlertRulesQueryHandler(_fixture.DbContext);

        return await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);
    }

    [Fact]
    public async Task Create_NamesTheRoleAndFacility_AndTheListShowsThemByName()
    {
        await CreateAsync(InventoryEventTypes.StockLowDetected, _storekeeperRoleId, _alphaId);

        var list = await ListAsync(null);

        var rule = Assert.Single(list.Value);
        Assert.Equal("Stock below its reorder point", rule.EventTitle);
        Assert.Equal("Storekeeper", rule.RecipientRoleName);
        Assert.Equal("Alpha Hospital", rule.FacilityName);
        Assert.True(rule.IsActive);
    }

    [Fact]
    public async Task Create_TheSameRoleForTheSameEventAndFacilityTwice_IsAConflict()
    {
        await CreateAsync(InventoryEventTypes.ItemExpiringSoon, _storekeeperRoleId, _alphaId);

        var again = await CreateHandler().Handle(
            new CreateAlertRuleCommand(InventoryEventTypes.ItemExpiringSoon, _storekeeperRoleId, _alphaId), CancellationToken.None);
        // The group-wide rule for the same event and role is a different statement, not a duplicate.
        var groupWide = await CreateHandler().Handle(
            new CreateAlertRuleCommand(InventoryEventTypes.ItemExpiringSoon, _storekeeperRoleId, null), CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("AlertRule.Duplicate", again.FirstError.Code);
        Assert.Equal(ErrorType.Conflict, again.FirstError.Type);
        Assert.True(groupWide.IsSuccess);
    }

    [Fact]
    public async Task Create_RefusesAnEventNobodyIsAlertedAbout_AndAnUnknownRole()
    {
        var validator = new CreateAlertRuleCommandValidator();
        Assert.False(validator.Validate(new CreateAlertRuleCommand(InventoryEventTypes.PurchaseOrderApproved, _storekeeperRoleId)).IsValid);
        Assert.True(validator.Validate(new CreateAlertRuleCommand(InventoryEventTypes.StockLowDetected, _storekeeperRoleId)).IsValid);

        var unknownRole = await CreateHandler().Handle(
            new CreateAlertRuleCommand(InventoryEventTypes.StockLowDetected, Guid.NewGuid()), CancellationToken.None);

        Assert.True(unknownRole.IsFailure);
        Assert.Equal("AlertRule.UnknownRole", unknownRole.FirstError.Code);
    }

    [Fact]
    public async Task List_ForAFacilityBoundReader_IsTheirOwnRulesAndTheGroupWideOnes()
    {
        await CreateAsync(InventoryEventTypes.StockLowDetected, _controllerRoleId);
        await CreateAsync(InventoryEventTypes.StockLowDetected, _storekeeperRoleId, _alphaId);
        await CreateAsync(InventoryEventTypes.StockLowDetected, _storekeeperRoleId, _betaId);

        var everyone = await ListAsync(null);
        var alpha = await ListAsync(_alphaId);

        Assert.Equal(3, everyone.Value.Count);
        Assert.Equal(2, alpha.Value.Count);
        Assert.DoesNotContain(alpha.Value, r => r.FacilityId == _betaId);
        Assert.Contains(alpha.Value, r => r.FacilityId == null);
    }

    [Fact]
    public async Task SwitchOff_KeepsTheRule_AndDelete_RemovesItFromTheList()
    {
        var id = await CreateAsync(InventoryEventTypes.KanbanBinEmptied, _storekeeperRoleId);

        var off = await new SetAlertRuleActiveCommandHandler(_fixture.UnitOfWork).Handle(new SetAlertRuleActiveCommand(id, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var listed = await ListAsync(null);

        Assert.True(off.IsSuccess);
        Assert.False(Assert.Single(listed.Value).IsActive);

        var deleted = await new DeleteAlertRuleCommandHandler(_fixture.UnitOfWork).Handle(new DeleteAlertRuleCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var missing = await new DeleteAlertRuleCommandHandler(_fixture.UnitOfWork).Handle(new DeleteAlertRuleCommand(id), CancellationToken.None);

        Assert.True(deleted.IsSuccess);
        Assert.Empty((await ListAsync(null)).Value);
        Assert.Equal("AlertRule.NotFound", missing.FirstError.Code);
    }

    [Fact]
    public async Task Seed_GivesEveryAlertableEventOneGroupWideRule_Once_AndKeepsADecisionAlreadyMade()
    {
        // The hospital already decided about low stock: a site rule, switched off. The seed must leave it alone.
        var decided = await CreateAsync(InventoryEventTypes.StockLowDetected, _storekeeperRoleId, _alphaId);
        await new SetAlertRuleActiveCommandHandler(_fixture.UnitOfWork).Handle(new SetAlertRuleActiveCommand(decided, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await InventoryAlertRuleSeeder.SeedAsync(_fixture.DbContext);
        await InventoryAlertRuleSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        var rules = await _fixture.DbContext.InventoryAlertRules.AsNoTracking().ToListAsync();

        Assert.Equal(AlertCatalog.EventTypesFor(AlertModule.Inventory).Count, rules.Count);
        Assert.Single(rules, r => r.EventType == InventoryEventTypes.StockLowDetected);
        Assert.All(rules.Where(r => r.EventType != InventoryEventTypes.StockLowDetected), r =>
        {
            Assert.Null(r.FacilityId);
            Assert.Equal(_controllerRoleId, r.RecipientRoleId);
            Assert.True(r.IsActive);
        });
    }

    [Fact]
    public async Task Catalog_OffersEveryAlertableEvent_TheRoles_AndTheActiveFacilities()
    {
        var catalog = await new GetAlertRuleCatalogQueryHandler(_fixture.DbContext).Handle(new GetAlertRuleCatalogQuery(), CancellationToken.None);

        Assert.True(catalog.IsSuccess);
        // Both modules since HIS-057: seven inventory events and five pharmacy ones, each tagged
        // with its module. The fifth pharmacy one is HIS-120's overdue first dose.
        Assert.Equal(12, catalog.Value.EventTypes.Count);
        Assert.Equal(7, catalog.Value.EventTypes.Count(e => e.Module == "Inventory"));
        Assert.Equal(5, catalog.Value.EventTypes.Count(e => e.Module == "Pharmacy"));
        Assert.Contains(catalog.Value.EventTypes, e => e.EventType == InventoryEventTypes.TemperatureExcursionDetected && e.Title == "Cold-chain temperature excursion");
        Assert.Equal(["Inventory Controller", "Storekeeper"], catalog.Value.Roles.Select(r => r.Name));
        Assert.Equal(["ALPHA", "BETA"], catalog.Value.Facilities.Select(f => f.Code));
    }

    public void Dispose() => _fixture.Dispose();
}
