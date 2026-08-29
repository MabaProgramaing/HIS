using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class LaborAndDeliveryTests
{
    private static LaborRecord ActiveLabor() =>
        LaborRecord.Create(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(-4), null);

    [Fact]
    public void Create_StartsActive_AndRaisesEvent()
    {
        var labor = ActiveLabor();

        Assert.Equal(LaborStatus.Active, labor.Status);
        Assert.Contains(labor.DomainEvents, e => e is LaborStartedDomainEvent);
    }

    [Fact]
    public void RecordMembraneRupture_Twice_Throws()
    {
        var labor = ActiveLabor();
        labor.RecordMembraneRupture(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => labor.RecordMembraneRupture(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_RequiresReason_AndClosesTheRecord()
    {
        var labor = ActiveLabor();

        Assert.Throws<ArgumentException>(() => labor.Cancel("  "));

        labor.Cancel("False labour, contractions settled.");

        Assert.Equal(LaborStatus.Cancelled, labor.Status);
        Assert.Throws<InvalidOperationException>(labor.MarkDelivered);
    }

    [Fact]
    public void Observation_WithNoClinicalValue_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => LaborObservation.Create(
            Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), notes: "looked fine"));

        Assert.Contains("at least one clinical value", ex.Message);
    }

    [Fact]
    public void Observation_OutOfRangeDilation_Throws()
    {
        Assert.Throws<ArgumentException>(() => LaborObservation.Create(
            Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), cervicalDilationCm: 11));
    }

    [Fact]
    public void AddNewborn_AssignsSequentialBirthOrder()
    {
        var delivery = DeliveryRecord.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow,
            DeliveryMode.SpontaneousVaginal, PerineumOutcome.Intact, Guid.NewGuid());

        var first = delivery.AddNewborn(NewbornSex.Female, BirthOutcome.LiveBirth, 3200, 8, 9, null, false, null);
        var second = delivery.AddNewborn(NewbornSex.Male, BirthOutcome.LiveBirth, 2900, 7, 9, null, true, null);

        Assert.Equal(1, first.BirthOrder);
        Assert.Equal(2, second.BirthOrder);
        Assert.Equal(2, delivery.Newborns.Count);
    }

    [Fact]
    public void AddNewborn_StillbirthWithPositiveApgar_Throws()
    {
        var delivery = DeliveryRecord.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow,
            DeliveryMode.EmergencyCaesarean, PerineumOutcome.Intact, Guid.NewGuid());

        Assert.Throws<ArgumentException>(() =>
            delivery.AddNewborn(NewbornSex.Male, BirthOutcome.Stillbirth, 2500, 3, null, null, true, null));
    }

    [Fact]
    public void AddNewborn_ApgarAboveTen_Throws()
    {
        var delivery = DeliveryRecord.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow,
            DeliveryMode.SpontaneousVaginal, PerineumOutcome.Episiotomy, Guid.NewGuid());

        Assert.Throws<ArgumentException>(() =>
            delivery.AddNewborn(NewbornSex.Female, BirthOutcome.LiveBirth, 3000, 11, null, null, false, null));
    }
}
