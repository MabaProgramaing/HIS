using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class WarehouseTests
{
    [Fact]
    public void Create_ValidArgs_SetsPropertiesAndDefaultsTypeToMainWarehouse()
    {
        var warehouse = Warehouse.Create("wh1", " Main Store ");

        Assert.Equal("WH1", warehouse.Code);
        Assert.Equal("Main Store", warehouse.Name);
        Assert.True(warehouse.IsActive);
        Assert.Equal(WarehouseType.MainWarehouse, warehouse.Type);
        Assert.Null(warehouse.AddressLine1);
        Assert.Null(warehouse.AddressLine2);
        Assert.Null(warehouse.City);
        Assert.Null(warehouse.Region);
        Assert.Null(warehouse.ManagerName);
        Assert.Null(warehouse.ManagerContact);
        Assert.Null(warehouse.CapacityNotes);
        Assert.False(warehouse.IsDepartmentDestination);
    }

    [Fact]
    public void Create_WithAllOptionalFields_SetsAndTrimsThem()
    {
        var warehouse = Warehouse.Create(
            "wh2",
            "Cold Store",
            WarehouseType.ColdStorage,
            arabicName: " مخزن بارد ",
            addressLine1: " Street 1 ",
            addressLine2: " Building A ",
            city: " Amman ",
            region: " Central ",
            managerName: " Jane Doe ",
            managerContact: " jane@example.com ",
            capacityNotes: " approx. 50 pallet positions ",
            isDepartmentDestination: true);

        Assert.Equal(WarehouseType.ColdStorage, warehouse.Type);
        Assert.Equal("مخزن بارد", warehouse.ArabicName);
        Assert.Equal("Street 1", warehouse.AddressLine1);
        Assert.Equal("Building A", warehouse.AddressLine2);
        Assert.Equal("Amman", warehouse.City);
        Assert.Equal("Central", warehouse.Region);
        Assert.Equal("Jane Doe", warehouse.ManagerName);
        Assert.Equal("jane@example.com", warehouse.ManagerContact);
        Assert.Equal("approx. 50 pallet positions", warehouse.CapacityNotes);
        Assert.True(warehouse.IsDepartmentDestination);
    }

    [Fact]
    public void Create_WhitespaceOptionalFields_AreStoredAsNull()
    {
        var warehouse = Warehouse.Create("wh3", "Depot", addressLine1: "   ", managerName: "   ", arabicName: "   ");

        Assert.Null(warehouse.AddressLine1);
        Assert.Null(warehouse.ManagerName);
        Assert.Null(warehouse.ArabicName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidCode_Throws(string? code)
    {
        Assert.Throws<ArgumentException>(() => Warehouse.Create(code!, "Name"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_InvalidName_Throws(string? name)
    {
        Assert.Throws<ArgumentException>(() => Warehouse.Create("WH1", name!));
    }

    [Fact]
    public void Update_ValidArgs_UpdatesFieldsButNotCode()
    {
        var warehouse = Warehouse.Create("WH1", "Original");

        warehouse.Update(
            "Updated Name",
            WarehouseType.Quarantine,
            arabicName: "اسم محدث",
            addressLine1: "Line1",
            addressLine2: "Line2",
            city: "City",
            region: "Region",
            managerName: "Manager",
            managerContact: "Contact",
            capacityNotes: "Notes",
            isDepartmentDestination: true);

        Assert.Equal("WH1", warehouse.Code);
        Assert.Equal("Updated Name", warehouse.Name);
        Assert.Equal(WarehouseType.Quarantine, warehouse.Type);
        Assert.Equal("اسم محدث", warehouse.ArabicName);
        Assert.Equal("Line1", warehouse.AddressLine1);
        Assert.Equal("Line2", warehouse.AddressLine2);
        Assert.Equal("City", warehouse.City);
        Assert.Equal("Region", warehouse.Region);
        Assert.Equal("Manager", warehouse.ManagerName);
        Assert.Equal("Contact", warehouse.ManagerContact);
        Assert.Equal("Notes", warehouse.CapacityNotes);
        Assert.True(warehouse.IsDepartmentDestination);
    }

    [Fact]
    public void Update_OmittingOptionalFields_ClearsThemAndResetsTypeToDefault()
    {
        var warehouse = Warehouse.Create("WH1", "Original", WarehouseType.ColdStorage, "Line1", managerName: "Manager");

        warehouse.Update("Updated Name");

        Assert.Equal(WarehouseType.MainWarehouse, warehouse.Type);
        Assert.Null(warehouse.AddressLine1);
        Assert.Null(warehouse.ManagerName);
        Assert.False(warehouse.IsDepartmentDestination);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_InvalidName_Throws(string? name)
    {
        var warehouse = Warehouse.Create("WH1", "Original");

        Assert.Throws<ArgumentException>(() => warehouse.Update(name!));
    }
}
