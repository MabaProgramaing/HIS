using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class IntakeOutputRecordTests
{
    [Fact]
    public void Create_RaisesDomainEvent()
    {
        var record = IntakeOutputRecord.Create(Guid.NewGuid(), Guid.NewGuid(), IntakeOutputType.Intake, "Oral", 250m, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(250m, record.AmountMl);
        Assert.Single(record.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyCategory_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            IntakeOutputRecord.Create(Guid.NewGuid(), Guid.NewGuid(), IntakeOutputType.Output, "", 100m, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithNegativeAmount_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            IntakeOutputRecord.Create(Guid.NewGuid(), Guid.NewGuid(), IntakeOutputType.Output, "Urine", -50m, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithoutEncounter_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            IntakeOutputRecord.Create(Guid.NewGuid(), Guid.Empty, IntakeOutputType.Intake, "IV", 500m, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
