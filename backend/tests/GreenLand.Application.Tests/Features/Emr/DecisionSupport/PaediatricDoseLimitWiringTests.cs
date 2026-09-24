using GreenLand.Application.Features.Emr.DecisionSupport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Emr.DecisionSupport;

/// <summary>
/// The two paediatric ceilings can now be set through the rule command surface (HIS-200).
///
/// <para>
/// <b>What was inert.</b> <c>MedicationDoseRule.SetPaediatricLimits</c> had exactly one caller and it was
/// in <c>tests/</c>. So <c>MaxDosePerKgPerDay</c> and <c>MaxSingleDosePerBsa</c> were null on every rule
/// that has ever existed, <c>DoseCalculationFeature</c>'s <c>Strictest(...)</c> of each returned null, and
/// two of the four clauses in <c>DoseCalculation.PaediatricCheck</c>'s exceedance test were dead code.
/// Single-dose and per-kilogram-single-dose checking always worked; <b>only the cumulative-daily and
/// body-surface-area ceilings were inert</b>, and this file does not claim more than that.
/// </para>
///
/// <para>
/// <b>No clinical values are shipped.</b> The command carries the two limits and defaults neither. What
/// counts as a safe daily or BSA ceiling is a pharmacy decision per medicine, and an invented number that
/// fires looks exactly like a checked one.
/// </para>
/// </summary>
public class PaediatricDoseLimitWiringTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateMedicationDoseRuleCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    private ListDecisionSupportRulesQueryHandler ListHandler() => new(_fixture.DbContext);

    private async Task<Guid> SaveRuleAsync(decimal? perKgPerDay = null, decimal? perBsa = null)
    {
        var definition = MedicationDefinition.Create("VANC", "Vancomycin");
        _fixture.DbContext.MedicationDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateMedicationDoseRuleCommand(
                definition.Id, "Vancomycin", "mg", "Formulary monograph",
                MaxSingleDose: 2000m,
                MaxDosePerKgPerDay: perKgPerDay,
                MaxSingleDosePerBsa: perBsa),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    // ---- Acceptance 1: the daily ceiling ---------------------------------------------------------

    [Fact]
    public async Task ARuleSavedWithADailyCeiling_ReadsItBack()
    {
        var ruleId = await SaveRuleAsync(perKgPerDay: 20m);

        var rules = await ListHandler().Handle(new ListDecisionSupportRulesQuery(), CancellationToken.None);
        var dto = Assert.Single(rules.Value.DoseRules, r => r.Id == ruleId);

        Assert.Equal(20m, dto.MaxDosePerKgPerDay);
        Assert.Null(dto.MaxSingleDosePerBsa);

        // And on the entity itself, since the DTO could have read a different field and still matched.
        var stored = _fixture.DbContext.MedicationDoseRules.Single(r => r.Id == ruleId);
        Assert.Equal(20m, stored.MaxDosePerKgPerDay);
    }

    [Fact]
    public void ADoseInsideTheSingleDoseCeilingButOverTheDailyOne_IsExceeded()
    {
        // 900 mg to a 60 kg patient is 15 mg/kg -- inside a 2000 mg absolute ceiling and inside a
        // 20 mg/kg single-dose ceiling. Twice a day it is 30 mg/kg/day, which is over the daily one.
        // Before this task the daily limit could not exist, so this dose read as Within.
        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 900m, weightKg: 60m, dosesPerDay: 2m,
            maxPerKg: 20m, maxPerKgPerDay: 20m, maxSingleDose: 2000m);

        Assert.Equal(DoseCheckOutcome.Exceeded, result.Outcome);
        Assert.Equal(30m, result.PerKgPerDay);
    }

    [Fact]
    public void TheSameDoseWithoutADailyCeiling_IsWithin()
    {
        // The control. Without this the test above would pass on any change that made everything
        // Exceeded.
        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 900m, weightKg: 60m, dosesPerDay: 2m,
            maxPerKg: 20m, maxPerKgPerDay: null, maxSingleDose: 2000m);

        Assert.Equal(DoseCheckOutcome.Within, result.Outcome);
    }

    // ---- Acceptance 2: the body-surface-area ceiling ---------------------------------------------

    [Fact]
    public async Task ARuleSavedWithABsaCeiling_ReadsItBack()
    {
        var ruleId = await SaveRuleAsync(perBsa: 500m);

        var rules = await ListHandler().Handle(new ListDecisionSupportRulesQuery(), CancellationToken.None);
        var dto = Assert.Single(rules.Value.DoseRules, r => r.Id == ruleId);

        Assert.Equal(500m, dto.MaxSingleDosePerBsa);
        Assert.Null(dto.MaxDosePerKgPerDay);
    }

    [Fact]
    public void ADoseOverTheBsaCeiling_IsExceeded()
    {
        // 1200 mg over 1.5 m² is 800 mg/m², over a 500 mg/m² ceiling, while still inside the 2000 mg
        // absolute ceiling.
        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 1200m, weightKg: 60m, dosesPerDay: 1m,
            maxPerKg: null, maxPerKgPerDay: null, maxSingleDose: 2000m,
            bodySurfaceAreaM2: 1.5m, maxPerBsa: 500m);

        Assert.Equal(DoseCheckOutcome.Exceeded, result.Outcome);
        Assert.Equal(800m, result.PerBsa);
    }

    // ---- Acceptance 3: the "be loud about it" guard --------------------------------------------

    [Fact]
    public void ADailyCeilingWithNoFrequency_NowReachesCannotEvaluate()
    {
        // The answer to Acceptance 3, as a test rather than a claim. The guard keys on the limit being
        // non-null while its input is missing -- so while the limit could never be non-null, the clause
        // was unreachable. It is reachable now.
        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 900m, weightKg: 60m, dosesPerDay: null,
            maxPerKg: null, maxPerKgPerDay: 20m, maxSingleDose: 2000m);

        Assert.Equal(DoseCheckOutcome.CannotEvaluate, result.Outcome);
    }

    [Fact]
    public void ABsaCeilingWithNoBodySurfaceArea_NowReachesCannotEvaluate()
    {
        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 900m, weightKg: 60m, dosesPerDay: 1m,
            maxPerKg: null, maxPerKgPerDay: null, maxSingleDose: 2000m,
            bodySurfaceAreaM2: null, maxPerBsa: 500m);

        Assert.Equal(DoseCheckOutcome.CannotEvaluate, result.Outcome);
    }

    // ---- The context correction (Acceptance 5) ---------------------------------------------------

    [Fact]
    public void TheNotApplicableBranch_WasAlreadyReachable_ContraryToTheTaskBrief()
    {
        // The brief said the all-null branch "can never be reached" because Create enforces at least one
        // limit. It enforces one of minSingleDose, maxSingleDose, maxSingleDosePerKg -- and
        // minSingleDose is NOT one of the four the check looks at. A rule carrying only a MINIMUM dose
        // therefore passes Create and presents four nulls to the check.
        var rule = MedicationDoseRule.Create(
            Guid.NewGuid(), "Vancomycin", "mg", "Formulary monograph", minSingleDose: 250m);

        Assert.Null(rule.MaxSingleDose);
        Assert.Null(rule.MaxSingleDosePerKg);
        Assert.Null(rule.MaxDosePerKgPerDay);
        Assert.Null(rule.MaxSingleDosePerBsa);

        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 900m, weightKg: 60m, dosesPerDay: 2m,
            maxPerKg: rule.MaxSingleDosePerKg, maxPerKgPerDay: rule.MaxDosePerKgPerDay,
            maxSingleDose: rule.MaxSingleDose, maxPerBsa: rule.MaxSingleDosePerBsa);

        Assert.Equal(DoseCheckOutcome.NotApplicable, result.Outcome);
    }

    // ---- The limits stay optional, and stay validated --------------------------------------------

    [Fact]
    public async Task ARuleThatSetsNeitherCeiling_IsUnaffected()
    {
        var ruleId = await SaveRuleAsync();

        var stored = _fixture.DbContext.MedicationDoseRules.Single(r => r.Id == ruleId);

        Assert.Null(stored.MaxDosePerKgPerDay);
        Assert.Null(stored.MaxSingleDosePerBsa);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ANonPositiveCeiling_IsRefusedByTheValidator(decimal limit)
    {
        var result = new CreateMedicationDoseRuleCommandValidator().Validate(
            new CreateMedicationDoseRuleCommand(
                Guid.NewGuid(), "Vancomycin", "mg", "Formulary monograph",
                MaxSingleDose: 2000m, MaxDosePerKgPerDay: limit));

        Assert.False(result.IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
