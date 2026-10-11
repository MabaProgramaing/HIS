using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Equipment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Equipment;

/// <summary>
/// The equipment reads, against a real database.
///
/// <para>
/// These exist because the register shipped with no rows in it and nothing ever asked it a question
/// with rows present. The list, the id lookup and the tag lookup all filtered the projected DTO
/// rather than the entity, and <c>EquipmentStatus</c> is stored through a string converter -- so the
/// moment there was anything to return, EF gave up with "The LINQ expression could not be
/// translated" and all three answered <b>500</b>. An in-memory provider would not have caught it:
/// it happily evaluates on the client what PostgreSQL cannot translate, which is the whole reason
/// this is a Postgres test.
/// </para>
/// </summary>
public class EquipmentQueryTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;

    public EquipmentQueryTests()
    {
        var category = ItemCategory.Create("EQUIP", "Medical Equipment");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        var item = Item.Create(
            "ITM-PUMP", "Volumetric Infusion Pump", category.Id, uom.Id,
            arabicName: "مضخة تسريب", type: ItemType.DeviceAsset);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _supplierId = supplier.Id;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // One of each interesting state: in service, closed two ways, and lost -- which is
        // deliberately not closed.
        var inService = EquipmentUnit.Create(_itemId, "EQ-00001", "NS-1", supplierId: _supplierId,
            warrantyExpiresOn: today.AddDays(40));
        var retired = EquipmentUnit.Create(_itemId, "EQ-00002", "NS-2", supplierId: _supplierId);
        var scrapped = EquipmentUnit.Create(_itemId, "EQ-00003", "NS-3");
        var lost = EquipmentUnit.Create(_itemId, "EQ-00004", "NS-4");

        retired.ChangeStatus(EquipmentStatus.Retired, today);
        scrapped.ChangeStatus(EquipmentStatus.Scrapped, today);
        lost.ChangeStatus(EquipmentStatus.Lost, today);

        _fixture.DbContext.EquipmentUnits.AddRange(inService, retired, scrapped, lost);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<Result<IReadOnlyList<EquipmentUnitDto>>> ListAsync(ListEquipmentUnitsQuery query) =>
        new ListEquipmentUnitsQueryHandler(_fixture.DbContext, new FakeDateTimeProvider())
            .Handle(query, CancellationToken.None);

    [RequiresPostgresFact]
    public async Task TheList_Translates_AndReturnsTheUnitsWithTheirCatalogueAndSupplier()
    {
        var result = await ListAsync(new ListEquipmentUnitsQuery());

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var rows = result.Value;

        // Retired and scrapped are hidden by default; lost is an open question and stays visible.
        Assert.Equal(["EQ-00001", "EQ-00004"], rows.Select(r => r.AssetTag));

        // The joins are the point of the projection: a tag alone does not say what the machine is.
        Assert.All(rows, r => Assert.Equal("ITM-PUMP", r.ItemCode));
        Assert.All(rows, r => Assert.Equal("Volumetric Infusion Pump", r.ItemName));

        // Left-joined, because donated kit has no supplier -- so present on one row and null on another.
        Assert.Equal("Supplier One", rows.Single(r => r.AssetTag == "EQ-00001").SupplierName);
        Assert.Null(rows.Single(r => r.AssetTag == "EQ-00004").SupplierName);
    }

    [RequiresPostgresFact]
    public async Task IncludeClosed_BringsBackTheRetiredAndScrappedOnes()
    {
        var result = await ListAsync(new ListEquipmentUnitsQuery(IncludeClosed: true));

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal(4, result.Value.Count);
    }

    [RequiresPostgresFact]
    public async Task AskingForAClosedStatus_Explicitly_StillFindsIt()
    {
        // The default hide-closed rule only applies when no status was asked for; asking for
        // Retired and getting nothing would be the filter arguing with itself.
        var result = await ListAsync(new ListEquipmentUnitsQuery(Status: EquipmentStatus.Retired));

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal("EQ-00002", Assert.Single(result.Value).AssetTag);
    }

    [RequiresPostgresFact]
    public async Task TheWarrantyHorizon_FindsWhatIsAboutToComeOffWarranty()
    {
        var within = await ListAsync(new ListEquipmentUnitsQuery(WarrantyExpiringWithinDays: 90));
        Assert.True(within.IsSuccess, within.IsFailure ? within.FirstError.Message : null);
        Assert.Equal("EQ-00001", Assert.Single(within.Value).AssetTag);

        var tooSoon = await ListAsync(new ListEquipmentUnitsQuery(WarrantyExpiringWithinDays: 10));
        Assert.True(tooSoon.IsSuccess, tooSoon.IsFailure ? tooSoon.FirstError.Message : null);
        Assert.Empty(tooSoon.Value);
    }

    [RequiresPostgresFact]
    public async Task Search_MatchesTheTag_TheSerial_AndTheCatalogue_CaseInsensitively()
    {
        // The catalogue half is an EXISTS against Items so the whole filter stays on the entity;
        // lower case has to work because a tag gets typed off a sticker.
        foreach (var term in new[] { "eq-00001", "ns-1", "infusion", "itm-pump" })
        {
            var result = await ListAsync(new ListEquipmentUnitsQuery(Search: term));

            Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
            Assert.Contains("EQ-00001", result.Value.Select(r => r.AssetTag));
        }
    }

    [RequiresPostgresFact]
    public async Task TheIdLookup_AndTheTagLookup_BothTranslate()
    {
        var id = await _fixture.DbContext.EquipmentUnits
            .Where(u => u.AssetTag == "EQ-00001")
            .Select(u => u.Id)
            .SingleAsync();

        var byId = await new GetEquipmentUnitQueryHandler(_fixture.DbContext, new FakeDateTimeProvider())
            .Handle(new GetEquipmentUnitQuery(id), CancellationToken.None);

        Assert.True(byId.IsSuccess, byId.IsFailure ? byId.FirstError.Message : null);
        Assert.Equal("EQ-00001", byId.Value.AssetTag);

        // Tags are stored upper-cased, and the scanner may read one off in lower case.
        var byTag = await new GetEquipmentUnitByTagQueryHandler(_fixture.DbContext, new FakeDateTimeProvider())
            .Handle(new GetEquipmentUnitByTagQuery("eq-00001"), CancellationToken.None);

        Assert.True(byTag.IsSuccess, byTag.IsFailure ? byTag.FirstError.Message : null);
        Assert.Equal(id, byTag.Value.Id);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
