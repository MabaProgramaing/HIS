using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class HrRequestTypeTests
{
    [Fact]
    public void Create_SetsFieldsAndIsActive()
    {
        var requestType = HrRequestType.Create("RESIGNATION", "Resignation", HrRequestInitiator.Employee, false, "استقالة");

        Assert.Equal("RESIGNATION", requestType.Code);
        Assert.Equal("Resignation", requestType.Name);
        Assert.Equal("استقالة", requestType.ArabicName);
        Assert.Equal(HrRequestInitiator.Employee, requestType.AllowedInitiator);
        Assert.False(requestType.RequiresAttachment);
        Assert.True(requestType.IsActive);
    }

    [Fact]
    public void Create_WithBlankCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => HrRequestType.Create("  ", "Resignation", HrRequestInitiator.Employee, false));
    }

    [Fact]
    public void Create_WithBlankName_Throws()
    {
        Assert.Throws<ArgumentException>(() => HrRequestType.Create("RESIGNATION", "  ", HrRequestInitiator.Employee, false));
    }

    [Fact]
    public void Update_ChangesFields()
    {
        var requestType = HrRequestType.Create("RESIGNATION", "Resignation", HrRequestInitiator.Employee, false);

        requestType.Update("Resignation Request", HrRequestInitiator.Manager, true, "طلب استقالة", "Updated description");

        Assert.Equal("Resignation Request", requestType.Name);
        Assert.Equal(HrRequestInitiator.Manager, requestType.AllowedInitiator);
        Assert.True(requestType.RequiresAttachment);
        Assert.Equal("طلب استقالة", requestType.ArabicName);
        Assert.Equal("Updated description", requestType.Description);
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var requestType = HrRequestType.Create("RESIGNATION", "Resignation", HrRequestInitiator.Employee, false);

        requestType.Deactivate();

        Assert.False(requestType.IsActive);
    }
}
