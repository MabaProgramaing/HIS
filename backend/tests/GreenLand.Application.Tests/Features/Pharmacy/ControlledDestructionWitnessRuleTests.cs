using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// A destruction witness is nobody who is already in the chain — enforced by the aggregate, not stated
/// in a comment (HIS-151).
///
/// <para>
/// <b>What was there before.</b> <c>ControlledCustody</c> carried three distinct people:
/// <c>CollectedByUserId</c>, <c>CollectionWitnessUserId</c> and <c>DestructionWitnessUserId</c>. The doc
/// comment on the third said it is <i>"never the same as the collection witness's signature"</i>. The
/// only expression anywhere near that claim was a <b>display property</b>, <c>IsWitnessedEndToEnd</c>,
/// and it compared the destruction witness to the <b>collector</b> — a different field, twenty lines
/// away. <b>So the comparison the comment named was made nowhere:</b> one person could witness the
/// collection and the destruction of a controlled drug, and the record reported a complete two-person
/// chain.
/// </para>
///
/// <para>
/// <b>Why a property was the wrong place regardless.</b> A property reports on a record that has already
/// been saved. At best it describes a breach after it happened; it cannot refuse one. The rule now lives
/// where the witness is recorded, and the property derives from it, so the two cannot drift apart again
/// the way they did.
/// </para>
/// </summary>
public class ControlledDestructionWitnessRuleTests
{
    private static readonly Guid Collector = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid CollectionWitness = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly Guid Destroyer = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");
    private static readonly Guid IndependentWitness = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000004");

    private static ControlledDestruction Collected() =>
        ControlledDestruction.Collect(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, DateTimeOffset.UtcNow, Collector, CollectionWitness);

    // ---- The three comparisons, one test each ------------------------------------------------------

    [Fact]
    public void TheDestructionWitness_CannotBeTheCollectionWitness()
    {
        // THE defect. This is the comparison the class comment promised and no line made.
        var custody = Collected();

        var error = Assert.Throws<ArgumentException>(() =>
            custody.Destroy(DateTimeOffset.UtcNow, Destroyer, CollectionWitness, null, "CERT-1"));

        Assert.Contains("witnessed the collection", error.Message);
        Assert.Equal("destructionWitnessUserId", error.ParamName);
    }

    [Fact]
    public void TheDestructionWitness_CannotBeTheCollector()
    {
        // The comparison the old display property DID make — kept, because it is also right. The task was
        // not to swap the operand: both are wanted.
        var custody = Collected();

        var error = Assert.Throws<ArgumentException>(() =>
            custody.Destroy(DateTimeOffset.UtcNow, Destroyer, Collector, null, "CERT-1"));

        Assert.Contains("collected the quantity", error.Message);
    }

    [Fact]
    public void TheDestructionWitness_CannotBeThePersonDestroying()
    {
        // The one comparison that was already enforced. Asserted here so a later refactor of the rule
        // cannot drop it while satisfying the two new ones.
        var custody = Collected();

        var error = Assert.Throws<ArgumentException>(() =>
            custody.Destroy(DateTimeOffset.UtcNow, Destroyer, Destroyer, null, "CERT-1"));

        Assert.Contains("person destroying", error.Message);
    }

    // ---- The legitimate case is untouched ----------------------------------------------------------

    [Fact]
    public void AWitnessInNeitherHalfOfTheChain_IsAccepted()
    {
        var custody = Collected();

        custody.Destroy(DateTimeOffset.UtcNow, Destroyer, IndependentWitness, null, "CERT-2026-014");

        Assert.Equal(ControlledDestructionStatus.Destroyed, custody.Status);
        Assert.Equal(IndependentWitness, custody.DestructionWitnessUserId);
    }

    [Fact]
    public void TheEndToEndDisplayValue_IsUnchangedForALegitimateChain()
    {
        // "The existing end-to-end display value is unchanged for every legitimate case" — the acceptance
        // clause that stops the fix from being a silent behaviour change for records that were always fine.
        var custody = Collected();

        custody.Destroy(DateTimeOffset.UtcNow, Destroyer, IndependentWitness, null, "CERT-2026-014");

        Assert.True(custody.IsWitnessedEndToEnd);
    }

    [Fact]
    public void ACollectedButNotYetDestroyedRecord_IsNotWitnessedEndToEnd()
    {
        // Unchanged from before: the property has always required the destruction to have happened.
        Assert.False(Collected().IsWitnessedEndToEnd);
    }

    // ---- The property and the rule cannot disagree again -------------------------------------------

    [Fact]
    public void TheDisplayProperty_AgreesWithTheEnforcedRule_ForEveryCombinationOfPeople()
    {
        // The two drifted apart because they stated the rule twice. They now share one expression, and
        // this asserts the consequence rather than the implementation: for every arrangement of the four
        // roles, a chain that the aggregate ACCEPTED reports true, and there is no arrangement that gets
        // saved and reports false. If someone re-inlines the comparison into the property, this fails.
        var people = new[] { Collector, CollectionWitness, Destroyer, IndependentWitness };

        foreach (var destroyer in people)
        {
            foreach (var witness in people)
            {
                var custody = Collected();
                var accepted = true;

                try
                {
                    custody.Destroy(DateTimeOffset.UtcNow, destroyer, witness, null, "CERT-1");
                }
                catch (ArgumentException)
                {
                    accepted = false;
                }

                Assert.Equal(accepted, custody.IsWitnessedEndToEnd);
            }
        }
    }
}
