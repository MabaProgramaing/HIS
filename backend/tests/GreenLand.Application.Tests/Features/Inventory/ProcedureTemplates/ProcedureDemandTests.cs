using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Application.Features.Inventory.ProcedureTemplates;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.ProcedureTemplates;

/// <summary>
/// Covers version binding, demand arithmetic, kit explosion, and shortage detection (spec §10.1,
/// §10.3, §11.1).
/// </summary>
public class ProcedureDemandTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero));

    private readonly Guid _gauzeId;
    private readonly Guid _sutureId;
    private readonly Guid _glovesId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;

    public ProcedureDemandTests()
    {
        var category = ItemCategory.Create("SURG", "Surgical");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var gauze = Item.Create("GAUZE", "Gauze Pad", category.Id, uom.Id);
        var suture = Item.Create("SUTURE", "Suture", category.Id, uom.Id);
        var gloves = Item.Create("GLOVES", "Sterile Gloves", category.Id, uom.Id);
        var warehouse = Warehouse.Create("THEATRE", "Theatre Store");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(gauze, suture, gloves);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _gauzeId = gauze.Id;
        _sutureId = suture.Id;
        _glovesId = gloves.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private PickLotSuggestionService SuggestionService() => new(_fixture.DbContext, _clock);

    private CalculateProcedureMaterialDemandQueryHandler DemandHandler() =>
        new(_fixture.DbContext, SuggestionService());

    private async Task StockOnHandAsync(Guid itemId, decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Creates a template with one published version containing the given lines.</summary>
    private async Task<Guid> TemplateAsync(
        params (Guid ItemId, decimal Quantity, bool Mandatory, Guid? KitId)[] lines)
    {
        var template = ProcedureTemplate.Create("APPEND", "Appendectomy");
        var version = template.AddVersion(new DateOnly(2026, 1, 1));

        foreach (var (itemId, quantity, mandatory, kitId) in lines)
            version.AddLine(itemId, quantity, _uomId, mandatory, logicalKitId: kitId);

        template.PublishVersion(version.VersionNumber);

        _fixture.DbContext.ProcedureTemplates.Add(template);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return template.Id;
    }

    private async Task<Guid> KitAsync(params (Guid ItemId, decimal Quantity, bool Mandatory)[] components)
    {
        var kit = LogicalKit.Create("SUT-01", "Suture Kit");

        foreach (var (itemId, quantity, mandatory) in components)
            kit.AddComponent(itemId, quantity, _uomId, mandatory);

        _fixture.DbContext.LogicalKits.Add(kit);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return kit.Id;
    }

    // ---- Editing something that already exists (HIS-104) ----------------------------------------
    //
    // Everything above builds an aggregate and saves it once, which is the path that was always
    // correct: a parent that is itself Added cascades Added to its whole graph. The three below come
    // back to an aggregate that is already in the table, which is the path that was broken and that
    // nothing here covered -- the child carries an Id assigned in the entity, so EF read the set key
    // as "this row exists" and turned the INSERT into an UPDATE of a row nobody wrote.

    [Fact]
    public async Task AddComponent_ToAKitThatAlreadyExists_InsertsTheComponent()
    {
        var kitId = await KitAsync((_sutureId, 2m, true));

        var result = await new AddKitComponentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new AddKitComponentCommand(kitId, _glovesId, 4m, _uomId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var components = await _fixture.DbContext.KitComponents.AsNoTracking()
            .Where(c => c.LogicalKitId == kitId)
            .ToListAsync();

        Assert.Equal(2, components.Count);
        Assert.Contains(components, c => c.Id == result.Value && c.ItemId == _glovesId && c.Quantity == 4m);
    }

    [Fact]
    public async Task AddVersion_ToATemplateThatAlreadyExists_InsertsTheVersion()
    {
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null));

        var result = await new AddProcedureTemplateVersionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(
                new AddProcedureTemplateVersionCommand(templateId, new DateOnly(2026, 6, 1), "Second edition"),
                CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var versions = await _fixture.DbContext.ProcedureTemplateVersions.AsNoTracking()
            .Where(v => v.ProcedureTemplateId == templateId)
            .ToListAsync();

        Assert.Equal(2, versions.Count);
        Assert.Contains(versions, v => v.Id == result.Value);
    }

    [Fact]
    public async Task AddBomLine_ToAVersionThatAlreadyExists_InsertsTheLine()
    {
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null));

        var version = await new AddProcedureTemplateVersionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new AddProcedureTemplateVersionCommand(templateId, new DateOnly(2026, 6, 1)), CancellationToken.None);

        Assert.True(version.IsSuccess, version.IsFailure ? version.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var versionNumber = await _fixture.DbContext.ProcedureTemplateVersions.AsNoTracking()
            .Where(v => v.Id == version.Value)
            .Select(v => v.VersionNumber)
            .SingleAsync();

        var result = await new AddProcedureBomLineCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(
                new AddProcedureBomLineCommand(templateId, versionNumber, _sutureId, 3m, _uomId),
                CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = await _fixture.DbContext.ProcedureBomLines.AsNoTracking()
            .Where(l => l.ProcedureTemplateVersionId == version.Value)
            .ToListAsync();

        Assert.Contains(lines, l => l.Id == result.Value && l.ItemId == _sutureId && l.StandardQuantity == 3m);
    }

    [Fact]
    public async Task Demand_MultipliesTheStandardQuantityByTheCaseCount()
    {
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null));
        await StockOnHandAsync(_gauzeId, 100m);

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(templateId, _warehouseId, Multiplier: 3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15m, result.Value.Lines.Single().RequiredQuantity);
    }

    [Fact]
    public async Task Demand_ExplodesAKitIntoItsComponents()
    {
        // One kit line containing two of each component, needed twice over.
        var kitId = await KitAsync((_sutureId, 2m, true), (_glovesId, 1m, true));
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null), (_sutureId, 2m, true, kitId));

        await StockOnHandAsync(_gauzeId, 100m);
        await StockOnHandAsync(_sutureId, 100m);
        await StockOnHandAsync(_glovesId, 100m);

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(templateId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // The kit line (quantity 2) explodes to 2x2 sutures and 2x1 gloves; the components are what
        // is actually stocked, so they are what the demand names.
        var suture = result.Value.Lines.Single(l => l.ItemCode == "SUTURE");
        var gloves = result.Value.Lines.Single(l => l.ItemCode == "GLOVES");

        Assert.Equal(4m, suture.RequiredQuantity);
        Assert.Equal(2m, gloves.RequiredQuantity);
        Assert.Equal(kitId, suture.FromKitId);
    }

    [Fact]
    public async Task Demand_SumsTheSameItemFromSeveralSources()
    {
        // Gauze appears both as its own line and inside the kit.
        var kitId = await KitAsync((_gauzeId, 3m, true));
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null), (_sutureId, 1m, true, kitId));

        await StockOnHandAsync(_gauzeId, 100m);

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(templateId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(8m, result.Value.Lines.Single(l => l.ItemCode == "GAUZE").RequiredQuantity);
    }

    [Fact]
    public async Task Demand_ReportsAShortageAgainstEligibleStock()
    {
        var templateId = await TemplateAsync((_gauzeId, 10m, true, null));
        await StockOnHandAsync(_gauzeId, 4m);

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(templateId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var line = result.Value.Lines.Single();
        Assert.Equal(6m, line.ShortageQuantity);
        Assert.Equal(1, result.Value.ShortageCount);
        Assert.True(result.Value.HasMandatoryShortage);
    }

    [Fact]
    public async Task Demand_CountsExpiredStockAsOnShelfButNotEligible()
    {
        var expired = StockLot.Create(_gauzeId, "LOT-OLD", new DateOnly(2026, 1, 1));
        _fixture.DbContext.StockLots.Add(expired);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _gauzeId, _warehouseId, 50m,
            stockLotId: expired.Id, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var templateId = await TemplateAsync((_gauzeId, 10m, true, null));

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(templateId, _warehouseId), CancellationToken.None);

        var line = result.Value.Lines.Single();

        // Plenty on the shelf, none of it usable -- exactly the case that must not read as "in stock".
        Assert.Equal(50m, line.AvailableQuantity);
        Assert.Equal(0m, line.EligibleQuantity);
        Assert.Equal(10m, line.ShortageQuantity);
    }

    [Fact]
    public async Task Demand_OptionalShortageDoesNotFlagAMandatoryShortage()
    {
        var templateId = await TemplateAsync((_gauzeId, 10m, true, null), (_sutureId, 5m, false, null));

        await StockOnHandAsync(_gauzeId, 100m);
        // No suture stock at all.

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(templateId, _warehouseId), CancellationToken.None);

        Assert.Equal(1, result.Value.ShortageCount);
        Assert.False(result.Value.HasMandatoryShortage);
    }

    [Fact]
    public async Task Demand_BindsToTheVersionInForceOnTheGivenDate()
    {
        var template = ProcedureTemplate.Create("APPEND", "Appendectomy");

        var v1 = template.AddVersion(new DateOnly(2026, 1, 1));
        v1.AddLine(_gauzeId, 5m, _uomId);
        template.PublishVersion(v1.VersionNumber);

        var v2 = template.AddVersion(new DateOnly(2026, 6, 1));
        v2.AddLine(_gauzeId, 12m, _uomId);
        template.PublishVersion(v2.VersionNumber);

        _fixture.DbContext.ProcedureTemplates.Add(template);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(_gauzeId, 100m);

        var march = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(template.Id, _warehouseId, AsOfDate: new DateOnly(2026, 3, 1)),
            CancellationToken.None);

        var today = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(template.Id, _warehouseId), CancellationToken.None);

        // A case in March ran under the January protocol; today's uses the current one.
        Assert.Equal(1, march.Value.TemplateVersionNumber);
        Assert.Equal(5m, march.Value.Lines.Single().RequiredQuantity);
        Assert.Equal(2, today.Value.TemplateVersionNumber);
        Assert.Equal(12m, today.Value.Lines.Single().RequiredQuantity);
    }

    [Fact]
    public async Task Demand_ForATemplateWithNoPublishedVersion_IsRejected()
    {
        var template = ProcedureTemplate.Create("APPEND", "Appendectomy");
        var draft = template.AddVersion(new DateOnly(2026, 1, 1));
        draft.AddLine(_gauzeId, 5m, _uomId);

        _fixture.DbContext.ProcedureTemplates.Add(template);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DemandHandler().Handle(
            new CalculateProcedureMaterialDemandQuery(template.Id, _warehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ProcedureTemplate.NoApplicableVersion", result.FirstError.Code);
    }

    [Fact]
    public async Task Reserve_HoldsEveryMandatoryLine()
    {
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null), (_sutureId, 2m, true, null));

        await StockOnHandAsync(_gauzeId, 100m);
        await StockOnHandAsync(_sutureId, 100m);

        var handler = new ReserveProcedureMaterialsCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() }, SuggestionService());

        var result = await handler.Handle(
            new ReserveProcedureMaterialsCommand(templateId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);

        var reserved = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == _warehouseId && b.StockStatus == StockStatus.Reserved)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(7m, reserved);
    }

    [Fact]
    public async Task Reserve_WithOneLineShort_HoldsNothing()
    {
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null), (_sutureId, 20m, true, null));

        await StockOnHandAsync(_gauzeId, 100m);
        await StockOnHandAsync(_sutureId, 3m);

        var handler = new ReserveProcedureMaterialsCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() }, SuggestionService());

        var result = await handler.Handle(
            new ReserveProcedureMaterialsCommand(templateId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ProcedureDemand.InsufficientStock", result.FirstError.Code);

        // A partially-reserved case gives false confidence that the theatre is stocked.
        var reserved = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == _warehouseId && b.StockStatus == StockStatus.Reserved)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(0m, reserved);
    }

    [Fact]
    public async Task Reserve_SkipsOptionalLinesByDefault()
    {
        var templateId = await TemplateAsync((_gauzeId, 5m, true, null), (_sutureId, 2m, false, null));

        await StockOnHandAsync(_gauzeId, 100m);
        await StockOnHandAsync(_sutureId, 100m);

        var handler = new ReserveProcedureMaterialsCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() }, SuggestionService());

        var result = await handler.Handle(
            new ReserveProcedureMaterialsCommand(templateId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Only the mandatory line is held: reserving what the case may not use creates phantom shortages.
        Assert.Equal(1, result.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
