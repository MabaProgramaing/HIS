using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The substitution rules on their own (spec §40; HIS-097).</summary>
public class SubstitutionRuleTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static SubstitutionRule Rule(
        SubstitutionRuleScope scope,
        SubstitutionDecision decision,
        Guid? scopeEntityId = null,
        Guid? facilityId = null,
        MedicationAlternativeType? alternativeType = null,
        DateOnly? from = null,
        DateOnly? to = null) =>
        SubstitutionRule.Create(
            scope, decision, from ?? new DateOnly(2026, 1, 1), facilityId, alternativeType, scopeEntityId, to);

    [Fact]
    public void AHospitalWithNoRulesBehavesExactlyAsItDidBefore()
    {
        // The line that matters on the morning this deploys: with no rules table, the governed
        // alternative row's own flag still decides, so nothing that worked yesterday is refused.
        Assert.Equal(SubstitutionDecision.Allowed, SubstitutionPolicy.DecisionFor(null, alternativeRequiresApproval: false));
        Assert.Equal(
            SubstitutionDecision.RequiresAcknowledgement,
            SubstitutionPolicy.DecisionFor(null, alternativeRequiresApproval: true));
    }

    [Fact]
    public void ARuleAboutOneMedicineBeatsARuleAboutItsClass()
    {
        var conceptId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        var rules = new[]
        {
            Rule(SubstitutionRuleScope.Enterprise, SubstitutionDecision.Allowed),
            Rule(SubstitutionRuleScope.TherapeuticClass, SubstitutionDecision.RequiresAcknowledgement, classId),
            Rule(SubstitutionRuleScope.Concept, SubstitutionDecision.Forbidden, conceptId),
        };

        var resolved = SubstitutionPolicy.Resolve(
            rules, MedicationAlternativeType.Generic, conceptId, null, classId, null, Today);

        Assert.Equal(SubstitutionDecision.Forbidden, resolved!.Decision);
        Assert.Equal(SubstitutionRuleScope.Concept, resolved.Scope);
    }

    [Fact]
    public void AFacilitysOwnRuleBeatsTheEnterprisesAtTheSameScope()
    {
        var facilityId = Guid.NewGuid();

        var rules = new[]
        {
            Rule(SubstitutionRuleScope.Enterprise, SubstitutionDecision.Allowed),
            Rule(SubstitutionRuleScope.Enterprise, SubstitutionDecision.Forbidden, facilityId: facilityId),
        };

        var atTheFacility = SubstitutionPolicy.Resolve(
            rules, MedicationAlternativeType.Generic, Guid.NewGuid(), null, null, facilityId, Today);

        Assert.Equal(SubstitutionDecision.Forbidden, atTheFacility!.Decision);

        // Another facility is not bound by it and keeps the enterprise position.
        var elsewhere = SubstitutionPolicy.Resolve(
            rules, MedicationAlternativeType.Generic, Guid.NewGuid(), null, null, Guid.NewGuid(), Today);

        Assert.Equal(SubstitutionDecision.Allowed, elsewhere!.Decision);
    }

    [Fact]
    public void ARuleThatNamesTheKindOfSwapIsMoreSpecificThanOneThatDoesNot()
    {
        var rules = new[]
        {
            Rule(SubstitutionRuleScope.Enterprise, SubstitutionDecision.Allowed),
            Rule(SubstitutionRuleScope.Enterprise, SubstitutionDecision.Forbidden,
                alternativeType: MedicationAlternativeType.TherapeuticInterchange),
        };

        // "Generics freely, interchange never" is the position most hospitals actually hold, and it
        // was not expressible before this task.
        var generic = SubstitutionPolicy.Resolve(
            rules, MedicationAlternativeType.Generic, Guid.NewGuid(), null, null, null, Today);

        var interchange = SubstitutionPolicy.Resolve(
            rules, MedicationAlternativeType.TherapeuticInterchange, Guid.NewGuid(), null, null, null, Today);

        Assert.Equal(SubstitutionDecision.Allowed, generic!.Decision);
        Assert.Equal(SubstitutionDecision.Forbidden, interchange!.Decision);
    }

    [Fact]
    public void ARuleOutsideItsDatesDoesNotApply()
    {
        var rule = Rule(
            SubstitutionRuleScope.Enterprise, SubstitutionDecision.Forbidden,
            from: new DateOnly(2026, 7, 1), to: new DateOnly(2026, 8, 1));

        Assert.False(SubstitutionPolicy.IsInEffect(rule, Today));
        Assert.True(SubstitutionPolicy.IsInEffect(rule, new DateOnly(2026, 7, 15)));
        Assert.False(SubstitutionPolicy.IsInEffect(rule, new DateOnly(2026, 9, 1)));

        // A withdrawn rule stops applying whatever its dates say.
        var live = Rule(SubstitutionRuleScope.Enterprise, SubstitutionDecision.Forbidden);
        Assert.True(SubstitutionPolicy.IsInEffect(live, Today));
        live.Deactivate();
        Assert.False(SubstitutionPolicy.IsInEffect(live, Today));
    }

    [Fact]
    public void ARuleAboutSomethingHasToNameIt()
    {
        Assert.Throws<ArgumentException>(() =>
            SubstitutionRule.Create(SubstitutionRuleScope.Concept, SubstitutionDecision.Forbidden, Today));

        // And the hospital-wide rule is about everything, so it names nothing.
        Assert.Throws<ArgumentException>(() =>
            SubstitutionRule.Create(
                SubstitutionRuleScope.Enterprise, SubstitutionDecision.Forbidden, Today, scopeEntityId: Guid.NewGuid()));

        Assert.Throws<ArgumentException>(() =>
            SubstitutionRule.Create(
                SubstitutionRuleScope.Enterprise, SubstitutionDecision.Allowed, Today,
                effectiveTo: new DateOnly(2025, 1, 1)));
    }

    [Fact]
    public void AnAcknowledgementIsAnswered_Once_AndARefusalSaysWhy()
    {
        var acknowledgement = SubstitutionAcknowledgement.Request(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), MedicationAlternativeType.TherapeuticInterchange,
            Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.False(acknowledgement.Allows);

        // "No" with no reason sends the pharmacist back to the same swap tomorrow.
        Assert.Throws<ArgumentException>(() =>
            acknowledgement.Decide(false, Guid.NewGuid(), DateTimeOffset.UtcNow));

        acknowledgement.Decide(true, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.True(acknowledgement.Allows);

        Assert.Throws<InvalidOperationException>(() =>
            acknowledgement.Decide(false, Guid.NewGuid(), DateTimeOffset.UtcNow, "Changed my mind"));
    }

    [Fact]
    public void DispensingWhatWasOrderedIsNotASubstitution()
    {
        var conceptId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => SubstitutionAcknowledgement.Request(
            Guid.NewGuid(), conceptId, conceptId, MedicationAlternativeType.Generic,
            Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
