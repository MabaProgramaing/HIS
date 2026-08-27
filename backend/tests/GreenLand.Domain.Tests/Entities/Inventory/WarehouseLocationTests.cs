using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class WarehouseLocationTests
{
    [Fact]
    public void Create_WithArabicName_TrimsAndSetsIt()
    {
        var location = WarehouseLocation.Create(Guid.NewGuid(), "LOC1", "Location One", " موقع واحد ");

        Assert.Equal("موقع واحد", location.ArabicName);
    }

    [Fact]
    public void Create_WithoutArabicName_IsNull()
    {
        var location = WarehouseLocation.Create(Guid.NewGuid(), "LOC1", "Location One");

        Assert.Null(location.ArabicName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WhitespaceArabicName_IsNull(string arabicName)
    {
        var location = WarehouseLocation.Create(Guid.NewGuid(), "LOC1", "Location One", arabicName);

        Assert.Null(location.ArabicName);
    }

    [Fact]
    public void Update_WithArabicName_TrimsAndSetsIt()
    {
        var location = WarehouseLocation.Create(Guid.NewGuid(), "LOC1", "Location One");

        location.Update("Updated Name", " اسم محدث ");

        Assert.Equal("اسم محدث", location.ArabicName);
    }

    [Fact]
    public void Update_OmittingArabicName_ClearsIt()
    {
        var location = WarehouseLocation.Create(Guid.NewGuid(), "LOC1", "Location One", "اسم عربي");

        location.Update("Updated Name");

        Assert.Null(location.ArabicName);
    }
}
