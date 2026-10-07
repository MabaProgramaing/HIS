using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// The decisions worth pinning are the ones that separate a tracked device from a stock quantity and
/// from a financial register row: an asset tag that is always comparable, a status that belongs to
/// the people who service the machine, and a capitalisation link that cannot be quietly rewritten.
/// </summary>
public class EquipmentUnitTests
{
    private static EquipmentUnit CreateUnit(string assetTag = "EQ-0001", string? serial = null) =>
        EquipmentUnit.Create(Guid.NewGuid(), assetTag, serial);

    [Fact]
    public void Create_NormalisesTheTagAndStartsInService()
    {
        var itemId = Guid.NewGuid();

        var unit = EquipmentUnit.Create(itemId, "  eq-0001  ", "  NS-77213  ", notes: "  by the window  ");

        // Upper-cased and trimmed for the same reason warehouse and item codes are: a tag read off a
        // sticker in lower case must find the machine that was registered in upper.
        Assert.Equal("EQ-0001", unit.AssetTag);
        Assert.Equal("NS-77213", unit.SerialNumber);
        Assert.Equal("by the window", unit.Notes);
        Assert.Equal(itemId, unit.ItemId);
        Assert.Equal(EquipmentStatus.InService, unit.Status);
        Assert.True(unit.IsAvailableForUse);
        Assert.False(unit.IsClosed);
    }

    [Fact]
    public void Create_TreatsABlankSerialAsAbsent()
    {
        // Low-value kit has no serial, and "" would make the filtered unique index treat every
        // dumbbell as the same serialised device.
        Assert.Null(CreateUnit(serial: "   ").SerialNumber);
        Assert.Null(CreateUnit(serial: null).SerialNumber);
    }

    [Fact]
    public void Create_RequiresAnItemAndATag()
    {
        Assert.Throws<ArgumentException>(() => EquipmentUnit.Create(Guid.Empty, "EQ-0001"));
        Assert.Throws<ArgumentException>(() => EquipmentUnit.Create(Guid.NewGuid(), "   "));
    }

    [Fact]
    public void Create_LeavesTheFinancialLinkEmpty()
    {
        // A dumbbell is tracked and never capitalised. If this were required, registering one would
        // mean inventing a GL account trio and a useful life for it.
        Assert.Null(CreateUnit().FixedAssetId);
    }

    [Fact]
    public void ChangeStatus_RetiringStampsTheDecommissionDate()
    {
        var unit = CreateUnit();

        unit.ChangeStatus(EquipmentStatus.Retired, new DateOnly(2026, 3, 1));

        Assert.Equal(EquipmentStatus.Retired, unit.Status);
        Assert.Equal(new DateOnly(2026, 3, 1), unit.DecommissionedOn);
        Assert.True(unit.IsClosed);
        Assert.False(unit.IsAvailableForUse);
    }

    [Fact]
    public void ChangeStatus_ReturningToServiceClearsTheDecommissionDate()
    {
        // A machine that came back was not decommissioned, whatever the record said in between.
        var unit = CreateUnit();
        unit.ChangeStatus(EquipmentStatus.Retired, new DateOnly(2026, 3, 1));

        unit.ChangeStatus(EquipmentStatus.InService, new DateOnly(2026, 4, 1));

        Assert.Equal(EquipmentStatus.InService, unit.Status);
        Assert.Null(unit.DecommissionedOn);
    }

    [Fact]
    public void ChangeStatus_AllowsLostToComeBack()
    {
        // Equipment really does turn up. Refusing this would teach people to register the same
        // machine twice, which is worse than trusting them.
        var unit = CreateUnit();
        unit.ChangeStatus(EquipmentStatus.Lost, new DateOnly(2026, 3, 1));

        Assert.False(unit.IsClosed); // still an open question, unlike scrapped
        Assert.Null(unit.DecommissionedOn);

        unit.ChangeStatus(EquipmentStatus.InService, new DateOnly(2026, 5, 1));

        Assert.Equal(EquipmentStatus.InService, unit.Status);
    }

    [Fact]
    public void ChangeStatus_IsAQuietNoOpWhenNothingChanges()
    {
        var unit = CreateUnit();
        unit.ChangeStatus(EquipmentStatus.Retired, new DateOnly(2026, 3, 1));

        unit.ChangeStatus(EquipmentStatus.Retired, new DateOnly(2026, 9, 9));

        // Not re-stamped: the device was decommissioned in March, not in September.
        Assert.Equal(new DateOnly(2026, 3, 1), unit.DecommissionedOn);
    }

    [Fact]
    public void ChangeStatus_RejectsAnUndefinedStatus()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateUnit().ChangeStatus((EquipmentStatus)99, new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public void PlaceAt_KeepsOnlyTheCurrentAnswer()
    {
        var unit = CreateUnit();
        var facilityId = Guid.NewGuid();
        var orgUnitId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var custodianUserId = Guid.NewGuid();

        unit.PlaceAt(facilityId, orgUnitId, roomId, custodianUserId);

        Assert.Equal(facilityId, unit.FacilityId);
        Assert.Equal(orgUnitId, unit.OrgUnitId);
        Assert.Equal(roomId, unit.RoomId);
        Assert.Equal(custodianUserId, unit.CustodianUserId);

        // Clearing is a real move -- a device returned to the store belongs to no ward.
        unit.PlaceAt(null, null, null, null);

        Assert.Null(unit.FacilityId);
        Assert.Null(unit.OrgUnitId);
        Assert.Null(unit.RoomId);
        Assert.Null(unit.CustodianUserId);
    }

    [Fact]
    public void PlaceAt_MovesTheFacilityWithTheDepartment()
    {
        // A machine sent to another site's ward has changed facility. Leaving the old one behind
        // would mis-scope every list and every warranty sweep that filters on it.
        var unit = CreateUnit();
        var siteA = Guid.NewGuid();
        var siteB = Guid.NewGuid();

        unit.PlaceAt(siteA, Guid.NewGuid(), null, null);
        Assert.Equal(siteA, unit.FacilityId);

        unit.PlaceAt(siteB, Guid.NewGuid(), null, null);
        Assert.Equal(siteB, unit.FacilityId);
    }

    [Fact]
    public void Capitalise_LinksTheRegisterRowAndIsIdempotent()
    {
        var unit = CreateUnit();
        var fixedAssetId = Guid.NewGuid();

        unit.Capitalise(fixedAssetId);
        unit.Capitalise(fixedAssetId);

        Assert.Equal(fixedAssetId, unit.FixedAssetId);
    }

    [Fact]
    public void Capitalise_RefusesASecondDifferentRegisterRow()
    {
        // Two register rows for one machine is the double count the whole conversion design exists
        // to prevent, so the entity refuses it rather than trusting every future caller.
        var unit = CreateUnit();
        unit.Capitalise(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => unit.Capitalise(Guid.NewGuid()));
    }

    [Fact]
    public void Capitalise_RejectsAnEmptyId()
    {
        Assert.Throws<ArgumentException>(() => CreateUnit().Capitalise(Guid.Empty));
    }

    [Fact]
    public void Update_ChangesTheDetailsAndLeavesTheTagAndStatusAlone()
    {
        var unit = CreateUnit("EQ-0001", "NS-1");
        var supplierId = Guid.NewGuid();

        unit.Update("NS-2", new DateOnly(2029, 3, 31), new DateOnly(2026, 1, 15), supplierId, "moved to bay 2");

        Assert.Equal("NS-2", unit.SerialNumber);
        Assert.Equal(new DateOnly(2029, 3, 31), unit.WarrantyExpiresOn);
        Assert.Equal(new DateOnly(2026, 1, 15), unit.CommissionedOn);
        Assert.Equal(supplierId, unit.SupplierId);
        Assert.Equal("moved to bay 2", unit.Notes);

        // The tag is what is physically stuck to the machine, and the status moves through its own
        // method so that retiring something always stamps a date.
        Assert.Equal("EQ-0001", unit.AssetTag);
        Assert.Equal(EquipmentStatus.InService, unit.Status);
    }
}
