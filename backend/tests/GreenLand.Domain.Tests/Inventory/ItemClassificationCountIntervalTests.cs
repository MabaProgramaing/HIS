using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Inventory;

/// <summary>
/// The stock-count cadence an ABC/VED pair implies (spec §25, §23.2).
///
/// The cases below are read off the specification rather than off the implementation: vital is
/// monthly whatever it costs, A is monthly whatever its criticality, and the cadence lengthens down
/// both axes. The last test is the one with teeth -- the switch covered every declared combination
/// and nothing else, so a class value outside the enum threw out of a property getter.
/// </summary>
public class ItemClassificationCountIntervalTests
{
    private static ItemClassification Classified(AbcClass? abc, VedClass? ved)
    {
        var classification = ItemClassification.Create(Guid.NewGuid());

        if (abc is not null)
        {
            classification.ApplyAbc(
                abc.Value, consumptionValue: 100m, cumulativeValuePercent: 50m,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30), DateTimeOffset.UtcNow);
        }

        if (ved is not null)
            classification.SetVed(ved.Value, setByUserId: null, DateTimeOffset.UtcNow, rationale: null);

        return classification;
    }

    [Fact]
    public void Unclassified_suggests_nothing()
    {
        Assert.Null(Classified(null, null).SuggestedCountIntervalDays);
    }

    [Theory]
    [InlineData(AbcClass.A, VedClass.Vital, 30)]
    [InlineData(AbcClass.C, VedClass.Vital, 30)]   // Criticality outranks spend.
    [InlineData(AbcClass.A, VedClass.Desirable, 30)]
    [InlineData(AbcClass.B, VedClass.Essential, 60)]
    [InlineData(AbcClass.B, VedClass.Desirable, 90)]
    [InlineData(AbcClass.C, VedClass.Essential, 120)]
    [InlineData(AbcClass.C, VedClass.Desirable, 180)]
    public void Both_axes_known_counts_by_the_stricter_of_the_two(AbcClass abc, VedClass ved, int expected)
    {
        Assert.Equal(expected, Classified(abc, ved).SuggestedCountIntervalDays);
    }

    [Theory]
    [InlineData(VedClass.Vital, 30)]
    [InlineData(VedClass.Essential, 60)]
    [InlineData(VedClass.Desirable, 180)]
    public void Ved_alone_is_enough_to_suggest_a_cadence(VedClass ved, int expected)
    {
        Assert.Equal(expected, Classified(null, ved).SuggestedCountIntervalDays);
    }

    [Theory]
    [InlineData(AbcClass.A, 30)]
    [InlineData(AbcClass.B, 90)]
    [InlineData(AbcClass.C, 180)]
    public void Abc_alone_is_enough_to_suggest_a_cadence(AbcClass abc, int expected)
    {
        Assert.Equal(expected, Classified(abc, null).SuggestedCountIntervalDays);
    }

    [Fact]
    public void A_class_value_outside_the_enum_reads_as_unclassified_rather_than_throwing()
    {
        // An enum field holds any integer, so a row written by a build that knows a fourth class comes
        // back here as one. Before the fallback arm this threw UnmatchedSwitchExpressionException from a
        // property getter -- failing the whole projection that touched it, not just this one row.
        var unknownAbc = Classified(null, null);
        unknownAbc.ApplyAbc(
            (AbcClass)99, consumptionValue: 100m, cumulativeValuePercent: 50m,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30), DateTimeOffset.UtcNow);

        Assert.Null(unknownAbc.SuggestedCountIntervalDays);

        // The same on the other axis, which only the ABC-is-null arms leave open.
        var unknownVed = Classified(null, null);
        unknownVed.SetVed((VedClass)99, setByUserId: null, DateTimeOffset.UtcNow, rationale: null);

        Assert.Null(unknownVed.SuggestedCountIntervalDays);
    }
}
