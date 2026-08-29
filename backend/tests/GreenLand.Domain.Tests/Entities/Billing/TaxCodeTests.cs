using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class TaxCodeTests
{
    private static TaxCode CreateTaxCode() => TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);

    [Fact]
    public void Create_ValidTaxCode_SetsAllFieldsAndStartsActive()
    {
        var taxCode = TaxCode.Create("vat15", " Standard VAT ", 15m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        Assert.Equal("VAT15", taxCode.Code);
        Assert.Equal("Standard VAT", taxCode.Name);
        Assert.Equal(15m, taxCode.Rate);
        Assert.Equal(new DateOnly(2026, 1, 1), taxCode.EffectiveFrom);
        Assert.Equal(new DateOnly(2026, 12, 31), taxCode.EffectiveTo);
        Assert.True(taxCode.IsActive);
    }

    [Fact]
    public void Create_ZeroRate_IsAllowed()
    {
        var taxCode = TaxCode.Create("ZERO", "Zero Rated", 0m, new DateOnly(2026, 1, 1), null);

        Assert.Equal(0m, taxCode.Rate);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxCode.Create("", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null));

    [Fact]
    public void Create_EmptyName_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxCode.Create("VAT15", "", 15m, new DateOnly(2026, 1, 1), null));

    [Fact]
    public void Create_NegativeRate_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TaxCode.Create("VAT15", "Standard VAT", -1m, new DateOnly(2026, 1, 1), null));

    [Fact]
    public void Create_EffectiveToBeforeEffectiveFrom_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 6, 1), new DateOnly(2026, 1, 1)));

    [Fact]
    public void IsEffectiveOn_WithinOpenEndedRange_ReturnsTrue()
    {
        var taxCode = CreateTaxCode();

        Assert.True(taxCode.IsEffectiveOn(new DateOnly(2030, 1, 1)));
    }

    [Fact]
    public void IsEffectiveOn_BeforeEffectiveFrom_ReturnsFalse()
    {
        var taxCode = CreateTaxCode();

        Assert.False(taxCode.IsEffectiveOn(new DateOnly(2025, 12, 31)));
    }

    [Fact]
    public void IsEffectiveOn_AfterEffectiveTo_ReturnsFalse()
    {
        var taxCode = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30));

        Assert.False(taxCode.IsEffectiveOn(new DateOnly(2026, 7, 1)));
    }

    [Fact]
    public void Deactivate_ActiveTaxCode_SetsIsActiveFalse()
    {
        var taxCode = CreateTaxCode();

        taxCode.Deactivate();

        Assert.False(taxCode.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedTaxCode_SetsIsActiveTrue()
    {
        var taxCode = CreateTaxCode();
        taxCode.Deactivate();

        taxCode.Reactivate();

        Assert.True(taxCode.IsActive);
    }
}
