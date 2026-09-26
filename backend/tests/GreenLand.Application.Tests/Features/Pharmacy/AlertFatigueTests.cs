using GreenLand.Application.Features.Pharmacy.Cds;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The alert-fatigue rules (spec §17; HIS-123), as pure functions.
///
/// <para>
/// <b>The one way this feature could do harm is by proposing a demotion on no evidence.</b> Eight of
/// the twelve rule kinds have no EMR alert stream at all, so an override rate for them cannot exist
/// — and a governance screen that reads "0% overridden" off an empty set would recommend demoting
/// the renal, pregnancy, controlled and look-alike checks first. Most of what follows exists to make
/// that impossible.
/// </para>
/// </summary>
public class CdsAlertFatigueRuleTests
{
    [Fact]
    public void ARuleThatNeverFired_HasNoOverrideRate_RatherThanZero()
    {
        // Null and 0 are opposite facts here: one means nobody minded it, the other means nobody
        // has asked it anything yet.
        Assert.Null(AlertFatigueRules.OverrideRate(0, 0));
        Assert.Equal(0m, AlertFatigueRules.OverrideRate(10, 0));
    }

    [Fact]
    public void TheOverrideRateIsOverridesPerFire()
    {
        Assert.Equal(50m, AlertFatigueRules.OverrideRate(10, 5));
        Assert.Equal(100m, AlertFatigueRules.OverrideRate(7, 7));
        Assert.Equal(33.3m, AlertFatigueRules.OverrideRate(3, 1));
    }

    [Fact]
    public void ADemotionIsNeverProposedWithoutData_HoweverTheThresholdsAreSet()
    {
        // The guarantee the whole feature rests on. Zero fires, any threshold, any minimum.
        Assert.False(AlertFatigueRules.ShouldProposeDemotion(0, 0, threshold: 80m, minimumFires: 20));
        Assert.False(AlertFatigueRules.ShouldProposeDemotion(0, 0, threshold: 0m, minimumFires: 0));
        Assert.False(AlertFatigueRules.ShouldProposeDemotion(0, 0, threshold: 1m, minimumFires: 1));
    }

    [Fact]
    public void AHighRateOnTooFewFires_IsNotEvidence()
    {
        // Two overrides out of two is 100% and means nothing. A threshold with no minimum volume
        // turns noise into a safety change.
        Assert.False(AlertFatigueRules.ShouldProposeDemotion(2, 2, threshold: 80m, minimumFires: 20));
        Assert.True(AlertFatigueRules.ShouldProposeDemotion(20, 20, threshold: 80m, minimumFires: 20));
    }

    [Fact]
    public void TheThresholdIsInclusive_AndUnderItProposesNothing()
    {
        Assert.True(AlertFatigueRules.ShouldProposeDemotion(100, 80, threshold: 80m, minimumFires: 20));
        Assert.False(AlertFatigueRules.ShouldProposeDemotion(100, 79, threshold: 80m, minimumFires: 20));
    }

    [Fact]
    public void TheEightKindsWithNoAlertStream_AreNamedRatherThanInferredFromAMissingEntry()
    {
        // "Not in the dictionary" and "we forgot" look identical to the next reader, and the
        // difference decides whether a governance screen may propose demoting them.
        Assert.Equal(8, CdsAlertTypeMap.WithoutAlertStream.Count);

        foreach (var kind in CdsAlertTypeMap.WithoutAlertStream)
        {
            Assert.False(CdsAlertTypeMap.HasAlertStream(kind));
            Assert.Empty(CdsAlertTypeMap.For(kind));
        }

        // And the four that do have one, with every EMR alert type accounted for exactly once -- either
        // mapped to a rule kind, or named as governed by none.
        var mapped = Enum.GetValues<CdsRuleKind>().Where(CdsAlertTypeMap.HasAlertStream).ToList();
        Assert.Equal(4, mapped.Count);

        var types = mapped.SelectMany(CdsAlertTypeMap.For).ToList();
        Assert.Equal(types.Count, types.Distinct().Count());

        // HIS-175: main added ClinicalAlertType.HighAlertMedication and no pharmacy rule kind governs it.
        // The count is split rather than raised, so the next alert type added still fails here.
        Assert.Equal(
            Enum.GetValues<ClinicalAlertType>().Length,
            types.Count + CdsAlertTypeMap.WithoutRuleKind.Count);

        foreach (var type in CdsAlertTypeMap.WithoutRuleKind)
        {
            Assert.False(CdsAlertTypeMap.HasRuleKind(type));
            Assert.DoesNotContain(type, types);
        }
    }

    [Fact]
    public void EveryEmrAlertType_IsEitherGovernedByARuleKindOrNamedAsGovernedByNone()
    {
        // The mirror of the test below, in the other direction (HIS-175). The map is a join between two
        // enums with no foreign key, so it rots from BOTH ends: a new CdsRuleKind nobody classified, and a
        // new ClinicalAlertType nobody claimed. Only the first end was guarded, which is why an alert type
        // arriving from main surfaced as an arithmetic mismatch rather than as a sentence naming it.
        foreach (var type in Enum.GetValues<ClinicalAlertType>())
        {
            Assert.True(
                CdsAlertTypeMap.HasRuleKind(type) ^ CdsAlertTypeMap.WithoutRuleKind.Contains(type),
                $"{type} is neither governed by a CDS rule kind nor named as governed by none.");
        }
    }

    [Fact]
    public void EveryRuleKind_IsEitherMappedOrNamedAsUnmapped_WithNothingLeftOver()
    {
        // The map is the join between two enums with no foreign key between them, so the thing that
        // rots is a new CdsRuleKind nobody classified. This fails the moment one is added.
        foreach (var kind in Enum.GetValues<CdsRuleKind>())
        {
            Assert.True(
                CdsAlertTypeMap.HasAlertStream(kind) ^ CdsAlertTypeMap.WithoutAlertStream.Contains(kind),
                $"{kind} is neither mapped to an alert type nor named as having no alert stream.");
        }
    }
}

/// <summary>
/// The demotion proposal entity (spec §17; HIS-123): what it refuses, and the trail it leaves.
/// </summary>
public class CdsDemotionProposalTests
{
    private static readonly DateOnly From = new(2026, 6, 1);
    private static readonly DateOnly To = new(2026, 6, 30);
    private static readonly DateTimeOffset At = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

    private static CdsDemotionProposal Raise(int fireCount = 100, int overriddenCount = 90) =>
        CdsDemotionProposal.Raise(
            CdsRuleKind.Interaction,
            VerificationIssueSeverity.Significant,
            observedInterruptive: true,
            VerificationIssueSeverity.Monitor,
            proposedInterruptive: false,
            From, To, fireCount, overriddenCount, 90m, Guid.NewGuid(), At);

    [Fact]
    public void ARuleThatNeverFired_CannotBeProposedForDemotion_AtTheEntityLevelToo()
    {
        // Not only in the handler: a rule with no evidence must be undemotable however it is
        // reached, because this is the one thing the feature must never get wrong.
        var ex = Assert.Throws<ArgumentException>(() => Raise(fireCount: 0, overriddenCount: 0));

        Assert.Contains("not the same as evidence of no harm", ex.Message);
    }

    [Fact]
    public void AProposalMustMakeTheRuleQuieter_OrItIsNotADemotion()
    {
        // Raising a rule's severity is a different decision with a different burden of proof, and
        // letting it through here would launder it as alert-fatigue work.
        Assert.Throws<ArgumentException>(() => CdsDemotionProposal.Raise(
            CdsRuleKind.Interaction,
            VerificationIssueSeverity.Monitor,
            observedInterruptive: false,
            VerificationIssueSeverity.Contraindicated,
            proposedInterruptive: true,
            From, To, 100, 90, 90m, Guid.NewGuid(), At));

        // Same severity but no longer interrupting is a demotion.
        Assert.True(CdsDemotionProposal.IsQuieter(
            VerificationIssueSeverity.Significant, true, VerificationIssueSeverity.Significant, false));

        // Same severity and still interrupting is not a change at all.
        Assert.False(CdsDemotionProposal.IsQuieter(
            VerificationIssueSeverity.Significant, true, VerificationIssueSeverity.Significant, true));
    }

    [Fact]
    public void MoreOverridesThanFires_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => Raise(fireCount: 10, overriddenCount: 11));
    }

    [Fact]
    public void TheEvidenceIsFrozenOntoTheRow_WithTheRuleVersionItWasMeasuredAgainst()
    {
        var proposal = CdsDemotionProposal.Raise(
            CdsRuleKind.Interaction,
            VerificationIssueSeverity.Significant,
            observedInterruptive: true,
            VerificationIssueSeverity.Monitor,
            proposedInterruptive: false,
            From, To, 100, 90, 90m, Guid.NewGuid(), At,
            cdsRuleId: Guid.NewGuid(),
            cdsRuleVersion: 3);

        // Counts move with every verification, so a proposal pointing at a live query would change
        // its own justification while a committee read it.
        Assert.Equal(100, proposal.FireCount);
        Assert.Equal(90, proposal.OverriddenCount);
        Assert.Equal(90m, proposal.OverrideRate);

        // Attributed to the version the overrides were actually made against (spec §17): a
        // verification from last month stays explicable against last month's rule.
        Assert.Equal(3, proposal.CdsRuleVersion);
        Assert.Equal(From, proposal.FromDate);
        Assert.Equal(To, proposal.ToDate);
    }

    [Fact]
    public void ADecisionWithoutAReason_IsRefused_AndADecidedProposalCannotBeDecidedTwice()
    {
        var proposal = Raise();
        var decider = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => proposal.Decline(decider, At, "   "));
        Assert.Throws<ArgumentException>(() => proposal.Accept(decider, At, Guid.NewGuid(), ""));

        proposal.Decline(decider, At, "The interaction is real and the overrides are the problem.");

        Assert.Equal(CdsDemotionProposalStatus.Declined, proposal.Status);
        Assert.False(proposal.IsOpen);
        Assert.Equal(decider, proposal.DecidedByUserId);
        Assert.Contains("interaction is real", proposal.DecisionNotes);

        // The trail is the point: a second decision would overwrite the first one's reason.
        Assert.Throws<InvalidOperationException>(() =>
            proposal.Accept(decider, At, Guid.NewGuid(), "Changed my mind."));
    }

    [Fact]
    public void AnAcceptanceNamesTheRuleVersionItProduced_SoTheTrailRunsFromEvidenceToChange()
    {
        var proposal = Raise();
        var resulting = Guid.NewGuid();

        proposal.Accept(Guid.NewGuid(), At, resulting, "Agreed at the P&T committee.");

        Assert.Equal(CdsDemotionProposalStatus.Accepted, proposal.Status);
        Assert.Equal(resulting, proposal.ResultingCdsRuleId);
        Assert.NotNull(proposal.DecidedAt);
    }
}

/// <summary>
/// The rollup itself (spec §17; HIS-123), against a database with nothing in it — which is the
/// state the harm this feature could do lives in.
/// </summary>
public class AlertFatigueReportTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero));

    private AlertFatigueReportQueryHandler Report() => new(_fixture.DbContext, _clock);

    [Fact]
    public async Task EveryRuleKindGetsARow_AndOneWithNothingBehindItSaysNoData_NotZeroPerCent()
    {
        var report = await Report().Handle(new AlertFatigueReportQuery(), CancellationToken.None);

        Assert.True(report.IsSuccess, report.IsFailure ? report.FirstError.Message : null);

        // All twelve, including the ones nothing feeds. A kind simply absent from the table reads
        // as "fine"; a kind that says "no data" reads as what it is.
        Assert.Equal(Enum.GetValues<CdsRuleKind>().Length, report.Value.Rows.Count);
        Assert.Equal(0, report.Value.RulesWithData);
        Assert.Equal(Enum.GetValues<CdsRuleKind>().Length, report.Value.RulesWithoutData);

        Assert.All(report.Value.Rows, row =>
        {
            Assert.False(row.HasData);

            // Null, never 0. The distinction the whole feature turns on.
            Assert.Null(row.OverrideRate);

            // And nothing is a demotion candidate, which is the harm this prevents.
            Assert.False(row.ProposesDemotion);
        });

        Assert.Equal(0, report.Value.DemotionCandidates);
    }

    [Fact]
    public async Task TheEightKindsWithNoAlertStream_SayWhyTheirRateCannotExist()
    {
        var report = await Report().Handle(new AlertFatigueReportQuery(), CancellationToken.None);

        foreach (var kind in CdsAlertTypeMap.WithoutAlertStream)
        {
            var row = Assert.Single(report.Value.Rows, r => r.Kind == kind);

            Assert.False(row.HasAlertStream);
            Assert.Empty(row.OverrideReasons);

            // The explanation has to distinguish "nothing fired this period" from "nothing can ever
            // fire", because the remedies are completely different.
            Assert.Contains("raises no alert", row.Explanation);
            Assert.Contains("Not a measured zero", row.Explanation);
        }
    }

    [Fact]
    public async Task APeriodThatEndsBeforeItStarts_IsRefused_RatherThanReturningNothingQuietly()
    {
        var backwards = await Report().Handle(
            new AlertFatigueReportQuery(new DateOnly(2026, 6, 30), new DateOnly(2026, 6, 1)),
            CancellationToken.None);

        Assert.True(backwards.IsFailure);
        Assert.Equal("AlertFatigue.BadPeriod", backwards.FirstError.Code);
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
