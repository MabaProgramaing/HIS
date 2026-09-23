using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Inventory;

/// <summary>
/// First-class GTIN and UDI on an item.
///
/// Before this, the only global identifier an item had was <see cref="Item.Barcode"/> — one free-text
/// string, matched literally, with no notion of a check digit and no way to record a UDI at all. That
/// is fine for a code the hospital printed itself and wrong for a regulated device, where the
/// identifier is a legal labelling requirement and the issuing agency determines how it decodes.
/// </summary>
public class ItemGlobalIdentifierTests
{
    private static Item NewItem(ItemType type = ItemType.Consumable) =>
        Item.Create("ITEM1", "Item One", Guid.NewGuid(), Guid.NewGuid(), type: type);

    [Fact]
    public void AGtin_IsStoredNormalisedWhicheverFormWasEntered()
    {
        var fromEan = NewItem();
        var fromGtin14 = NewItem();

        fromEan.SetGlobalIdentifiers("5901234123457");
        fromGtin14.SetGlobalIdentifiers("05901234123457");

        Assert.Equal("05901234123457", fromEan.Gtin);
        Assert.Equal(fromEan.Gtin, fromGtin14.Gtin);
    }

    /// <summary>
    /// The one that earns the field. A mistyped GTIN that is merely stored looks perfectly normal on
    /// screen and scans as nothing for the rest of the item's life.
    /// </summary>
    [Fact]
    public void AGtinThatFailsItsCheckDigit_IsRefused()
    {
        var item = NewItem();

        var ex = Assert.Throws<ArgumentException>(() => item.SetGlobalIdentifiers("5901234123456"));

        Assert.Contains("check digit", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(item.Gtin);
    }

    [Fact]
    public void ABlankGtin_ClearsIt()
    {
        var item = NewItem();
        item.SetGlobalIdentifiers("5901234123457");

        item.SetGlobalIdentifiers(null);

        Assert.Null(item.Gtin);
    }

    [Fact]
    public void AUdi_IsStoredWithItsIssuingAgency()
    {
        var item = NewItem(ItemType.Implant);

        item.SetGlobalIdentifiers("5901234123457", "  +H123456789012345/  ", UdiIssuingAgency.Hibcc);

        Assert.Equal("+H123456789012345/", item.UdiDeviceIdentifier);
        Assert.Equal(UdiIssuingAgency.Hibcc, item.UdiIssuingAgency);
    }

    /// <summary>
    /// Half a UDI is worse than none: the record looks populated in every list and report, and the
    /// identifier cannot actually be decoded without knowing whose scheme it follows.
    /// </summary>
    [Theory]
    [InlineData("+H123456789012345/", null)]
    [InlineData(null, UdiIssuingAgency.Gs1)]
    public void AUdiMissingOneHalf_IsRefused(string? deviceIdentifier, UdiIssuingAgency? agency)
    {
        var item = NewItem(ItemType.Implant);

        Assert.Throws<ArgumentException>(() => item.SetGlobalIdentifiers(null, deviceIdentifier, agency));
    }

    /// <summary>
    /// The DI names the model and lives on the item; the PI varies per unit and does not. What the
    /// item records is which parts of the PI its labels must carry, derived from the tracking flags so
    /// the two cannot contradict each other.
    /// </summary>
    [Fact]
    public void TheRequiredProductionIdentifiers_FollowTheTrackingFlags()
    {
        var untracked = Item.Create("A", "A", Guid.NewGuid(), Guid.NewGuid());

        var implant = Item.Create(
            "B", "B", Guid.NewGuid(), Guid.NewGuid(),
            lotTrackingRequired: true, expiryTrackingRequired: true,
            serialTrackingRequired: true, type: ItemType.Implant);

        Assert.Equal(UdiProductionIdentifiers.None, untracked.RequiredProductionIdentifiers);
        Assert.Equal(
            UdiProductionIdentifiers.LotNumber | UdiProductionIdentifiers.ExpiryDate
            | UdiProductionIdentifiers.SerialNumber,
            implant.RequiredProductionIdentifiers);
    }

    [Theory]
    [InlineData(ItemType.Implant, true)]
    [InlineData(ItemType.DeviceAsset, true)]
    [InlineData(ItemType.Drug, false)]
    [InlineData(ItemType.Consumable, false)]
    public void RegulatedDevices_AreTheOnesNeedingAUdi(ItemType type, bool expected) =>
        Assert.Equal(expected, NewItem(type).IsRegulatedDevice);

    /// <summary>
    /// The GTIN is a separate field from the legacy barcode, not a rename of it. An item can carry a
    /// hospital-printed internal code and a manufacturer GTIN at once, and they are different things.
    /// </summary>
    [Fact]
    public void TheGtin_IsIndependentOfTheLegacyBarcode()
    {
        var item = Item.Create("A", "A", Guid.NewGuid(), Guid.NewGuid(), barcode: "INTERNAL-0001");

        item.SetGlobalIdentifiers("5901234123457");

        Assert.Equal("INTERNAL-0001", item.Barcode);
        Assert.Equal("05901234123457", item.Gtin);
    }
}
