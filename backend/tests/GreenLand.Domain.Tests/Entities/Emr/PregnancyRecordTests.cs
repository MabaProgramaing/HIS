using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class PregnancyRecordTests
{
    private static PregnancyRecord CreateRecord() =>
        PregnancyRecord.Create(Guid.NewGuid(), new DateOnly(2027, 3, 15), gravidity: 2, parity: 1, lastMenstrualPeriodDate: new DateOnly(2026, 6, 8));

    [Fact]
    public void Create_SetsStatusActive_AndRaisesDomainEvent()
    {
        var record = CreateRecord();

        Assert.Equal(PregnancyStatus.Active, record.Status);
        Assert.Single(record.DomainEvents);
    }

    [Fact]
    public void Create_WithZeroGravidity_Throws()
    {
        Assert.Throws<ArgumentException>(() => PregnancyRecord.Create(Guid.NewGuid(), new DateOnly(2027, 3, 15), gravidity: 0, parity: 0));
    }

    [Fact]
    public void Create_WithNegativeParity_Throws()
    {
        Assert.Throws<ArgumentException>(() => PregnancyRecord.Create(Guid.NewGuid(), new DateOnly(2027, 3, 15), gravidity: 1, parity: -1));
    }

    [Fact]
    public void Conclude_AsDelivered_SetsStatusAndOutcome()
    {
        var record = CreateRecord();

        record.Conclude(PregnancyStatus.Delivered, new DateOnly(2027, 3, 10), "Live birth, vaginal delivery, 39+2 weeks");

        Assert.Equal(PregnancyStatus.Delivered, record.Status);
        Assert.Equal(new DateOnly(2027, 3, 10), record.ConcludedDate);
        Assert.Equal("Live birth, vaginal delivery, 39+2 weeks", record.Outcome);
    }

    [Fact]
    public void Conclude_WithActiveStatus_Throws()
    {
        var record = CreateRecord();

        Assert.Throws<ArgumentException>(() => record.Conclude(PregnancyStatus.Active, new DateOnly(2027, 3, 10), null));
    }

    [Fact]
    public void Conclude_AlreadyConcluded_ThrowsInvalidOperation()
    {
        var record = CreateRecord();
        record.Conclude(PregnancyStatus.Delivered, new DateOnly(2027, 3, 10), "Delivered");

        Assert.Throws<InvalidOperationException>(() => record.Conclude(PregnancyStatus.MiscarriedOrLost, new DateOnly(2027, 3, 12), null));
    }
}
