using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class AnatomicalStructureTests
{
    [Fact]
    public void Create_NormalizesCodeToLowercase()
    {
        var structure = AnatomicalStructure.Create(" KNEE ", "Knee", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true);

        Assert.Equal("knee", structure.Code);
        Assert.True(structure.IsActive);
    }

    [Fact]
    public void Create_WithEmptyCode_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            AnatomicalStructure.Create("", "Knee", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true));
    }
}
