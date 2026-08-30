using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

/// <summary>
/// Shift handover (spec §37). The point of acknowledgement is that it closes the loop: until the
/// incoming nurse says they received it, care has not actually been handed over -- and once they
/// have, the record must not change underneath them.
/// </summary>
public class NursingHandoverTests
{
    [Fact]
    public void AHandoverWithoutASituationIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Handover("   "));
    }

    [Fact]
    public void ANewHandoverIsNotYetAcknowledged()
    {
        var handover = Handover();

        Assert.False(handover.IsAcknowledged);
        Assert.Null(handover.AcknowledgedAt);
        Assert.Null(handover.AcknowledgedBy);
    }

    [Fact]
    public void TheOutgoingNurseCanStillReviseAnUnacknowledgedHandover()
    {
        var handover = Handover();

        handover.Update("Now febrile 38.9", "Admitted with pneumonia", "Deteriorating", "Chase the blood cultures", "Watch the sats");

        Assert.Equal("Now febrile 38.9", handover.Situation);
        Assert.Equal("Chase the blood cultures", handover.Recommendation);
        Assert.Equal("Watch the sats", handover.WatchItems);
    }

    [Fact]
    public void AnAcknowledgedHandoverIsFrozen()
    {
        var handover = Handover();
        handover.Acknowledge(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.True(handover.IsAcknowledged);
        Assert.Throws<InvalidOperationException>(() => handover.Update("Rewritten", null, null, null, null));
    }

    [Fact]
    public void AHandoverIsAcknowledgedOnlyOnce()
    {
        var handover = Handover();
        handover.Acknowledge(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => handover.Acknowledge(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void BlankNarrativeFieldsAreStoredAsAbsentRatherThanEmpty()
    {
        var handover = Handover();

        handover.Update("Stable overnight", "   ", "", null, "  ");

        Assert.Null(handover.Background);
        Assert.Null(handover.Assessment);
        Assert.Null(handover.WatchItems);
    }

    private static NursingHandover Handover(string situation = "Stable overnight, on IV antibiotics") =>
        NursingHandover.Create(
            Guid.NewGuid(),
            new DateOnly(2026, 8, 28),
            NursingShift.Night,
            situation,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);
}
