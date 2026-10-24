using GreenLand.Domain.Entities.FacilityLayout;

namespace GreenLand.Domain.Tests.Entities.FacilityLayout;

public class FacilitySpaceTests
{
    private static readonly Guid FloorId = Guid.NewGuid();

    [Fact]
    public void Create_NormalisesTheCode_AndKeepsTheNumberAsDrawn()
    {
        var space = FacilitySpace.Create(FloorId, " f1-617a ", "617'", "W.C.", "دورة مياه", FacilitySpaceType.Toilet, 3m, 1m, 2m);

        Assert.Equal("F1-617A", space.Code);
        Assert.Equal("617'", space.DrawingNumber);
        Assert.True(space.IsActive);
        Assert.False(space.IsBedSpace);
    }

    [Theory]
    [InlineData("", "Name", "اسم")]
    [InlineData("F1-1", "", "اسم")]
    [InlineData("F1-1", "Name", "")]
    public void Create_RequiresCodeAndBothNames(string code, string nameEn, string nameAr)
    {
        Assert.Throws<ArgumentException>(() =>
            FacilitySpace.Create(FloorId, code, null, nameEn, nameAr, FacilitySpaceType.Office, null, 0, 0));
    }

    [Fact]
    public void Create_RejectsANonPositiveArea()
    {
        Assert.Throws<ArgumentException>(() =>
            FacilitySpace.Create(FloorId, "F1-1", null, "Office", "مكتب", FacilitySpaceType.Office, 0m, 0, 0));
    }

    [Theory]
    [InlineData(FacilitySpaceType.PatientRoom)]
    [InlineData(FacilitySpaceType.Isolation)]
    public void BedSpaces_LinkToTheirWardRoom(FacilitySpaceType type)
    {
        var space = FacilitySpace.Create(FloorId, "F1-628", "628", "Patient Room", "غرفة مرضى", type, 22.85m, 4m, 20m);
        var roomId = Guid.NewGuid();

        space.LinkEmrRoom(roomId);

        Assert.Equal(roomId, space.EmrRoomId);
    }

    [Fact]
    public void OnlyBedSpaces_BecomeWardRooms()
    {
        var pharmacy = FacilitySpace.Create(FloorId, "B1-317", "317", "Pharmacy", "الصيدلية", FacilitySpaceType.Pharmacy, 33.15m, 1m, 1m);

        Assert.Throws<InvalidOperationException>(() => pharmacy.LinkEmrRoom(Guid.NewGuid()));
    }

    [Fact]
    public void Floor_RequiresAPositiveHeight_AndAPlanSize()
    {
        Assert.Throws<ArgumentException>(() => FacilityFloor.Create(Guid.NewGuid(), "F1", "First", "الأول", 1, 3.6m, 0m));

        var floor = FacilityFloor.Create(Guid.NewGuid(), "f1", "First", "الأول", 1, 3.6m, 3.6m);
        Assert.Equal("F1", floor.Code);
        Assert.Throws<ArgumentException>(() => floor.SetPlan("F1.webp", 0, 0, 0, 10, "[]"));

        floor.SetPlan("F1.webp", 0, 0, 30.3m, 23.5m, "");
        Assert.Equal("[]", floor.WallsJson);
    }
}
