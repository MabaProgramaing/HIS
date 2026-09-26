using GreenLand.Application.Features.Pharmacy.DoseSafety;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The dose arithmetic against its published equations (spec §20; HIS-088).
///
/// These are the tests worth having on this feature. Everything else here is plumbing that a
/// compiler or a reviewer would catch; a renal equation that is quietly 15% wrong is not, and the
/// number it produces goes into a dose.
/// </summary>
public class DoseCalculationFormulaTests
{
    [Fact]
    public void CockcroftGault_MatchesItsPublishedEquation_AndTakesTheFemaleFactor()
    {
        // (140 - 60) x 70 / (72 x 1.0) = 77.8 mL/min.
        Assert.Equal(77.8m, DoseCalculationFormulas.CockcroftGault(60, isFemale: false, 70m, 1.0m));

        // The same patient, female: x 0.85 = 66.1 mL/min.
        Assert.Equal(66.1m, DoseCalculationFormulas.CockcroftGault(60, isFemale: true, 70m, 1.0m));

        // A raised creatinine halves it: (140 - 60) x 70 / (72 x 2.0) = 38.9 mL/min -- the difference
        // between a full dose and a reduced one.
        Assert.Equal(38.9m, DoseCalculationFormulas.CockcroftGault(60, isFemale: false, 70m, 2.0m));
    }

    [Fact]
    public void CockcroftGault_RefusesToGuess_WhenAnInputIsMissingOrImpossible()
    {
        Assert.Null(DoseCalculationFormulas.CockcroftGault(null, false, 70m, 1.0m));
        Assert.Null(DoseCalculationFormulas.CockcroftGault(60, null, 70m, 1.0m));
        Assert.Null(DoseCalculationFormulas.CockcroftGault(60, false, null, 1.0m));
        Assert.Null(DoseCalculationFormulas.CockcroftGault(60, false, 70m, null));
        Assert.Null(DoseCalculationFormulas.CockcroftGault(60, false, 70m, 0m));
    }

    [Fact]
    public void CkdEpi2021_MatchesItsPublishedEquation_AndIsNotCockcroftGault()
    {
        // 142 x min(Scr/0.9, 1)^-0.302 x max(Scr/0.9, 1)^-1.200 x 0.9938^60 = 86.2 mL/min/1.73m2.
        Assert.Equal(86.2m, DoseCalculationFormulas.CkdEpi2021(60, isFemale: false, 1.0m));

        // Female: kappa 0.7, alpha -0.241, x 1.012 = 64.5.
        Assert.Equal(64.5m, DoseCalculationFormulas.CkdEpi2021(60, isFemale: true, 1.0m));

        // The point of recording the method: the same patient, two equations, eight mL/min apart --
        // which is the difference between two dosing bands for several antimicrobials.
        Assert.NotEqual(
            DoseCalculationFormulas.CockcroftGault(60, false, 70m, 1.0m),
            DoseCalculationFormulas.CkdEpi2021(60, false, 1.0m));
    }

    [Fact]
    public void SerumCreatinine_IsNormalisedFromWhateverTheLaboratoryReported()
    {
        // 88.4 micromol/L is 1 mg/dL by definition.
        Assert.Equal(1.000m, DoseCalculationFormulas.ToMgPerDl(88.4m, "µmol/L"));
        Assert.Equal(1.0m, DoseCalculationFormulas.ToMgPerDl(1.0m, "mg/dL"));
        Assert.Null(DoseCalculationFormulas.ToMgPerDl(null, "mg/dL"));
        Assert.Null(DoseCalculationFormulas.ToMgPerDl(0m, "mg/dL"));
    }

    [Fact]
    public void BodySurfaceArea_IsMosteller()
    {
        // sqrt(175 x 70 / 3600) = 1.84 m2.
        Assert.Equal(1.84m, DoseCalculationFormulas.BodySurfaceArea(70m, 175m));
        Assert.Null(DoseCalculationFormulas.BodySurfaceArea(70m, null));
    }

    [Fact]
    public void InfusionRate_IsTheVolumeOverTheOrderedTime()
    {
        // 250 mL over 30 minutes is 500 mL/hour.
        Assert.Equal(500m, DoseCalculationFormulas.RateMlPerHour(250m, 30));

        // 1000 mL over 24 hours is 41.67 mL/hour.
        Assert.Equal(41.67m, DoseCalculationFormulas.RateMlPerHour(1000m, 1440));

        // 1 g in 250 mL is 4 mg/mL.
        Assert.Equal(4m, DoseCalculationFormulas.ConcentrationMgPerMl(1000m, 250m));

        Assert.Null(DoseCalculationFormulas.RateMlPerHour(250m, null));
        Assert.Null(DoseCalculationFormulas.RateMlPerHour(250m, 0));
    }

    [Fact]
    public void ThePaediatricCheck_FlagsAPerKilogramBreach()
    {
        // 15 mg/kg ordered against a 10 mg/kg ceiling, at 20 kg.
        var breach = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 300m, weightKg: 20m, dosesPerDay: null, maxPerKg: 10m, maxPerKgPerDay: null, maxSingleDose: null);

        Assert.Equal(DoseCheckOutcome.Exceeded, breach.Outcome);
        Assert.Equal(15m, breach.PerKg);

        var within = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 150m, weightKg: 20m, dosesPerDay: null, maxPerKg: 10m, maxPerKgPerDay: null, maxSingleDose: null);

        Assert.Equal(DoseCheckOutcome.Within, within.Outcome);
        Assert.Equal(7.5m, within.PerKg);
    }

    [Fact]
    public void ThePaediatricCheck_CatchesADoseThatIsOnlyWrongFourTimesADay()
    {
        // 7.5 mg/kg is inside the single-dose ceiling; four of them is 30 mg/kg against a daily 25.
        var result = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 150m, weightKg: 20m, dosesPerDay: 4, maxPerKg: 10m, maxPerKgPerDay: 25m, maxSingleDose: null);

        Assert.Equal(DoseCheckOutcome.Exceeded, result.Outcome);
        Assert.Equal(7.5m, result.PerKg);
        Assert.Equal(30m, result.PerKgPerDay);
    }

    [Fact]
    public void ThePaediatricCheck_FlagsABodySurfaceAreaBreach_AndAnAbsoluteCeiling()
    {
        var perBsa = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 400m, weightKg: 70m, dosesPerDay: null, maxPerKg: null, maxPerKgPerDay: null,
            maxSingleDose: null, bodySurfaceAreaM2: 1.84m, maxPerBsa: 200m);

        Assert.Equal(DoseCheckOutcome.Exceeded, perBsa.Outcome);
        Assert.Equal(217.391m, perBsa.PerBsa);

        var ceiling = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 5000m, weightKg: 70m, dosesPerDay: null, maxPerKg: 100m, maxPerKgPerDay: null, maxSingleDose: 4000m);

        Assert.Equal(DoseCheckOutcome.Exceeded, ceiling.Outcome);
    }

    [Fact]
    public void ThePaediatricCheck_SaysSoWhenItCouldNotCheck_RatherThanPassing()
    {
        // A per-kilogram limit with no weight is the case worth being loud about: it looks evaluated.
        var noWeight = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 300m, weightKg: null, dosesPerDay: null, maxPerKg: 10m, maxPerKgPerDay: null, maxSingleDose: null);

        Assert.Equal(DoseCheckOutcome.CannotEvaluate, noWeight.Outcome);

        // A daily limit with no frequency is the same failure.
        var noFrequency = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 150m, weightKg: 20m, dosesPerDay: null, maxPerKg: null, maxPerKgPerDay: 25m, maxSingleDose: null);

        Assert.Equal(DoseCheckOutcome.CannotEvaluate, noFrequency.Outcome);

        // No rule at all is not a failure; it is simply not a question.
        var noRule = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 300m, weightKg: null, dosesPerDay: null, maxPerKg: null, maxPerKgPerDay: null, maxSingleDose: null);

        Assert.Equal(DoseCheckOutcome.NotApplicable, noRule.Outcome);
    }
}

/// <summary>Which class an order falls in, and what the resolver then says about it (HIS-088).</summary>
public class ParameterRiskClassTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public void TheStrictestApplicableClassWins()
    {
        Assert.Equal(ParameterRiskClass.Standard,
            ParameterRiskClassifier.ClassOf(false, false, false, false, false));

        Assert.Equal(ParameterRiskClass.HepaticAdjusted,
            ParameterRiskClassifier.ClassOf(false, false, false, false, true));

        Assert.Equal(ParameterRiskClass.RenalAdjusted,
            ParameterRiskClassifier.ClassOf(false, false, false, true, true));

        Assert.Equal(ParameterRiskClass.Paediatric,
            ParameterRiskClassifier.ClassOf(false, false, true, true, true));

        // A high-alert infusion for a child of a renally cleared drug is all four; it is governed as
        // the strictest.
        Assert.Equal(ParameterRiskClass.HighAlert,
            ParameterRiskClassifier.ClassOf(true, false, true, true, true));

        Assert.Equal(ParameterRiskClass.HighAlert,
            ParameterRiskClassifier.ClassOf(false, true, false, false, false));
    }

    [Fact]
    public async Task WithNothingConfigured_ThePolicyIsWhatItWasBeforeThisExisted()
    {
        var resolver = new PatientParameterPolicyResolver(_fixture.DbContext, Options.Create(new PharmacyOptions()));

        var resolved = await resolver.ResolveAllAsync(null, CancellationToken.None);

        var standard = resolved[ParameterRiskClass.Standard];
        Assert.Equal(PatientParameterPolicyResolver.BuiltInScope, standard.ScopeSource);
        Assert.Equal(7, standard.MaxAge.WeightAdultDays);
        Assert.Equal(3, standard.MaxAge.CreatinineDays);
        Assert.Equal(RenalFunctionMethod.CockcroftGault, standard.RenalMethod);

        // The two classes where a stale number is the dose refuse by default; the rest keep the
        // documented override, because a block people route around is worse than a recorded exception.
        Assert.True(standard.AllowStaleOverride);
        Assert.True(resolved[ParameterRiskClass.RenalAdjusted].AllowStaleOverride);
        Assert.False(resolved[ParameterRiskClass.Paediatric].AllowStaleOverride);
        Assert.False(resolved[ParameterRiskClass.HighAlert].AllowStaleOverride);
    }

    [Fact]
    public async Task AFacilitysOwnRowBeatsTheEnterprisesAndBothBeatTheBuiltIn()
    {
        var db = _fixture.DbContext;
        var organization = Domain.Entities.Hr.Organization.Create("ORG", "GreenLand");
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();

        var site = Domain.Entities.Hr.Facility.Create(organization.Id, "NORTH", "North", Domain.Entities.Hr.FacilityType.Hospital);
        db.Facilities.Add(site);
        await db.SaveChangesAsync();
        var facility = site.Id;

        db.PatientParameterFreshnessPolicies.Add(PatientParameterFreshnessPolicy.Create(
            null, ParameterRiskClass.RenalAdjusted, 5, 5, 60, allowStaleOverride: true));
        db.PatientParameterFreshnessPolicies.Add(PatientParameterFreshnessPolicy.Create(
            facility, ParameterRiskClass.RenalAdjusted, 2, 1, 14, allowStaleOverride: false, RenalFunctionMethod.CkdEpi2021));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var resolver = new PatientParameterPolicyResolver(db, Options.Create(new PharmacyOptions()));

        var enterprise = (await resolver.ResolveAllAsync(null, CancellationToken.None))[ParameterRiskClass.RenalAdjusted];
        Assert.Equal("Enterprise", enterprise.ScopeSource);
        Assert.Equal(5, enterprise.MaxAge.CreatinineDays);

        var own = (await resolver.ResolveAllAsync(facility, CancellationToken.None))[ParameterRiskClass.RenalAdjusted];
        Assert.Equal("Facility", own.ScopeSource);
        Assert.Equal(1, own.MaxAge.CreatinineDays);
        Assert.False(own.AllowStaleOverride);
        Assert.Equal(RenalFunctionMethod.CkdEpi2021, own.RenalMethod);

        // A class nobody configured still falls through to the built-in.
        var untouched = (await resolver.ResolveAllAsync(facility, CancellationToken.None))[ParameterRiskClass.Standard];
        Assert.Equal(PatientParameterPolicyResolver.BuiltInScope, untouched.ScopeSource);
    }

    [Fact]
    public void AMaximumAgeHasToBeAPeriodAPersonCouldMeasureIn()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PatientParameterFreshnessPolicy.Create(
            null, ParameterRiskClass.Standard, 0, 3, 30, true));

        Assert.Throws<ArgumentOutOfRangeException>(() => PatientParameterFreshnessPolicy.Create(
            null, ParameterRiskClass.Standard, 7, 3, 400, true));
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>
/// The calculation as the verification keeps it (spec §20; HIS-088): refused where the class refuses,
/// recorded beside the signature where it is allowed.
/// </summary>
public class DoseCalculationRecordingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new()
    {
        UserId = Guid.NewGuid(),
        GrantedPermissions =
        [
            "pharmacy:verification:perform",
            VerifyPharmacyOrderCommand.OverrideStaleParametersPermissionCode,
        ],
    };

    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private VerifyPharmacyOrderCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture),
            PharmacyTestData.CdsRules(_fixture));

    [Fact]
    public async Task AVerificationKeepsTheArithmeticItWasSignedOn()
    {
        var world = await BuildWorldAsync(highAlert: false, creatinineAgeDays: 1);

        var result = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        var calculation = await _fixture.DbContext.DoseCalculations.SingleAsync(c => c.PharmacyOrderId == world.OrderId);

        Assert.Equal(result.Value.Id, calculation.PharmacyVerificationId);
        Assert.True(calculation.InputsFresh);
        Assert.Equal(70m, calculation.WeightKg);
        Assert.Equal(46, calculation.AgeYears);

        // The inputs are kept beside the answer, and the answer names the equation that produced it.
        Assert.Equal(RenalFunctionMethod.CockcroftGault, calculation.RenalMethod);
        Assert.Equal(DoseCalculationFormulas.CockcroftGaultVersion, calculation.RenalMethodVersion);
        Assert.Equal(
            DoseCalculationFormulas.CockcroftGault(46, false, 70m, calculation.SerumCreatinineMgDl),
            calculation.RenalFunctionMlMin);

        // 1000 mg at 70 kg is 14.286 mg/kg against the seeded 10 mg/kg ceiling -- and the record
        // still says it could not conclude, because the rule also sets a daily limit and a
        // verification has no frequency to check it with. That distinction is the point: a signature
        // that claimed a check it could not perform would be worse than one that says so.
        Assert.Equal(DoseCheckOutcome.CannotEvaluate, calculation.PaediatricOutcome);
        Assert.Equal(14.286m, calculation.DosePerKg);
        Assert.Equal(10m, calculation.MaxDosePerKg);
        Assert.Equal(20m, calculation.MaxDosePerKgPerDay);
        Assert.Null(calculation.DosePerKgPerDay);
        Assert.Contains("could not be checked", calculation.Notes);
    }

    [Fact]
    public async Task AHighAlertOrder_RefusesAStaleParameter_RatherThanOfferingAnOverride()
    {
        var world = await BuildWorldAsync(highAlert: true, creatinineAgeDays: 5);

        var blocked = await Handler().Handle(
            new VerifyPharmacyOrderCommand(
                world.OrderId, 1, VerificationOutcome.Verified, null, false, null,
                OverrideStaleParameters: true,
                StaleParameterOverrideReason: "Nephrology reviewed today; repeat creatinine pending"),
            CancellationToken.None);

        // The permission and the reason are both present and neither helps: this is the class where
        // the missing number is the dose.
        Assert.True(blocked.IsFailure);
        Assert.Equal("PharmacyVerification.ParametersRefused", blocked.FirstError.Code);
        Assert.Contains("HighAlert", blocked.FirstError.Message);

        // A clarification is still not a signature, and is still not gated.
        var clarification = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.ClarificationRequired, "Which dose?", false, null),
            CancellationToken.None);

        Assert.True(clarification.IsSuccess, clarification.IsFailure ? clarification.FirstError.Message : null);
    }

    [Fact]
    public async Task ThePharmacistsOwnCalculation_TakesTheInfusionTheOrderCannotState()
    {
        var world = await BuildWorldAsync(highAlert: false, creatinineAgeDays: 1);
        _currentUser.GrantedPermissions = ["pharmacy:dose-calculations:record"];

        var handler = new RecordDoseCalculationCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock,
            new PatientParameterEvaluator(_fixture.DbContext, Options.Create(new PharmacyOptions())));

        var result = await handler.Handle(
            new RecordDoseCalculationCommand(world.OrderId, DosesPerDay: 2, TotalVolumeMl: 250m, DurationMinutes: 60),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        // 250 mL in an hour is 250 mL/hour, and 1 g in 250 mL is 4 mg/mL.
        Assert.Equal(250m, result.Value.RateMlPerHour);
        Assert.Equal(4m, result.Value.ConcentrationMgPerMl);

        // Two of these a day is 28.572 mg/kg against a 20 mg/kg/day ceiling.
        Assert.Equal(28.572m, result.Value.DosePerKgPerDay);
        Assert.Equal(DoseCheckOutcome.Exceeded, result.Value.PaediatricOutcome);
    }

    private sealed record World(Guid OrderId, Guid PatientId);

    private async Task<World> BuildWorldAsync(bool highAlert, int creatinineAgeDays)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var prescriber = AppUser.Create("prescriber", "hash", PersonName.Create("Dr", "Presc"), ContactInfo.Create("prescriber@example.test"));
        db.AppUsers.AddRange(pharmacist, prescriber);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-3), providerId: prescriber.Id);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        db.VitalSigns.Add(VitalSigns.Create(patient.Id, encounter.Id, prescriber.Id, _clock.UtcNow.AddDays(-1), weightKg: 70m, heightCm: 175m));

        var labOrder = ClinicalOrder.Create(
            patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, prescriber.Id, "Renal panel",
            _clock.UtcNow.AddDays(-creatinineAgeDays));
        db.ClinicalOrders.Add(labOrder);

        var creatinine = LaboratoryResult.Create(
            patient.Id, labOrder.Id, LaboratoryDomain.Chemistry, "Creatinine", numericResult: 80m, unit: "µmol/L",
            resultedAt: _clock.UtcNow.AddDays(-creatinineAgeDays));
        creatinine.Verify(prescriber.Id, _clock.UtcNow.AddDays(-creatinineAgeDays));
        db.LaboratoryResults.Add(creatinine);

        var definition = MedicationDefinition.Create("VANC", "Vancomycin");
        db.MedicationDefinitions.Add(definition);
        await db.SaveChangesAsync();

        // The EMR's dose rules are the source of the limits; pharmacy reads them rather than keeping
        // a second copy that could disagree.
        var rule = MedicationDoseRule.Create(
            definition.Id, "Vancomycin", "mg", "Formulary monograph", maxSingleDose: 2000m, maxSingleDosePerKg: 10m);
        rule.SetPaediatricLimits(maxDosePerKgPerDay: 20m, maxSingleDosePerBsa: null);
        db.MedicationDoseRules.Add(rule);

        var concept = MedicationConcept.Create(
            "VANC-1G", "Vancomycin", catalogs.DoseFormId, catalogs.RouteId,
            isHighAlert: highAlert, requiresRenalAdjustment: true, medicationDefinitionId: definition.Id);
        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Vancomycin", "1 g", MedicationRoute.IV, "BD", new DateOnly(2026, 6, 1),
            prescriber.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Vancomycin 1 g", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, doseDisplay: "1 g", doseValue: 1000m);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, patient.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
