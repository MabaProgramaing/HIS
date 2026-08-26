using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class SupplierTests
{
    [Fact]
    public void Create_WithArabicName_TrimsAndSetsIt()
    {
        var supplier = Supplier.Create("SUP1", "Supplier One", arabicName: " مورد واحد ");

        Assert.Equal("مورد واحد", supplier.ArabicName);
    }

    [Fact]
    public void Create_WithoutArabicName_IsNull()
    {
        var supplier = Supplier.Create("SUP1", "Supplier One");

        Assert.Null(supplier.ArabicName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WhitespaceArabicName_IsNull(string arabicName)
    {
        var supplier = Supplier.Create("SUP1", "Supplier One", arabicName: arabicName);

        Assert.Null(supplier.ArabicName);
    }

    [Fact]
    public void Update_WithArabicName_TrimsAndSetsIt()
    {
        var supplier = Supplier.Create("SUP1", "Supplier One");

        supplier.Update("Updated Name", null, null, " اسم محدث ");

        Assert.Equal("اسم محدث", supplier.ArabicName);
    }

    [Fact]
    public void Update_OmittingArabicName_ClearsIt()
    {
        var supplier = Supplier.Create("SUP1", "Supplier One", arabicName: "اسم عربي");

        supplier.Update("Updated Name", null, null);

        Assert.Null(supplier.ArabicName);
    }
}
