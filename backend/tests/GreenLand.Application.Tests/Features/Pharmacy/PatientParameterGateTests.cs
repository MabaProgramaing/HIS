using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The staleness policy on its own (spec §35, HIS-055): which parameters an order needs and when they are too old.</summary>
public class PatientParameterPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly ParameterMaxAgeOptions Policy = new();

    private static ChartSnapshot Chart(
        DateOnly? dob = null,
        decimal? weight = 70m,
        DateTimeOffset? weightAt = null,
        decimal? creatinine = 80m,
        DateTimeOffset? creatinineAt = null,
        IReadOnlyList<HepaticFlagDto>? hepatic = null) =>
        new(
            dob ?? new DateOnly(1980, 1, 1),
            BiologicalSex.Male,
            weight,
            weightAt ?? Now.AddDays(-2),
            175m,
            Now.AddDays(-2),
            creatinine,
            "µmol/L",
            creatinineAt ?? Now.AddDays(-1),
            null,
            null,
            hepatic ?? []);

    [Fact]
    public void AnUnflaggedAdultOrder_NeedsNothing_AndStillShowsTheAges()
    {
        var result = PatientParameterPolicy.Evaluate(Chart(weightAt: Now.AddDays(-30)), false, false, Now, Policy);

        Assert.False(result.VerificationBlocked);
        Assert.All(result.Parameters, p => Assert.False(p.Required));
        Assert.Equal(ParameterFreshness.Stale, result.Parameters.Single(p => p.Kind == ParameterKind.Weight).Freshness);
        Assert.Equal(46, result.AgeYears);
        Assert.False(result.IsPaediatric);
        Assert.Equal(1.84m, result.BodySurfaceAreaM2);
    }

    [Fact]
    public void ARenalFlaggedOrder_PassesWithFreshWeightAndCreatinine_AndEstimatesClearance()
    {
        var result = PatientParameterPolicy.Evaluate(Chart(), true, false, Now, Policy);

        Assert.False(result.VerificationBlocked);
        Assert.True(result.Parameters.Single(p => p.Kind == ParameterKind.Weight).Required);
        Assert.True(result.Parameters.Single(p => p.Kind == ParameterKind.Creatinine).Required);
        // Cockcroft-Gault: (140 - 46) x 70 / (72 x 80/88.4) = 101.0 mL/min.
        Assert.Equal(101.0m, result.EstimatedCreatinineClearanceMlMin);
    }

    [Fact]
    public void ARenalFlaggedOrder_IsBlockedByAStaleCreatinine_AndByAMissingWeight()
    {
        var stale = PatientParameterPolicy.Evaluate(Chart(creatinineAt: Now.AddDays(-4)), true, false, Now, Policy);
        Assert.True(stale.VerificationBlocked);
        Assert.Contains(stale.BlockingReasons, r => r.StartsWith("Renal function") && r.Contains("4 days old") && r.Contains("limit is 3"));
        Assert.Null(stale.EstimatedCreatinineClearanceMlMin);

        var missing = PatientParameterPolicy.Evaluate(Chart(weight: null), true, false, Now, Policy);
        Assert.True(missing.VerificationBlocked);
        Assert.Contains("Weight is not on the chart.", missing.BlockingReasons);
    }

    [Fact]
    public void AChild_NeedsAWeightFromTheLastDay_WhateverTheMedication()
    {
        var child = new DateOnly(2020, 3, 15);

        var yesterday = PatientParameterPolicy.Evaluate(Chart(dob: child, weightAt: Now.AddHours(-20)), false, false, Now, Policy);
        Assert.True(yesterday.IsPaediatric);
        Assert.Equal(6, yesterday.AgeYears);
        Assert.False(yesterday.VerificationBlocked);
        Assert.Equal(1, yesterday.Parameters.Single(p => p.Kind == ParameterKind.Weight).MaxAgeDays);

        var twoDays = PatientParameterPolicy.Evaluate(Chart(dob: child, weightAt: Now.AddDays(-2)), false, false, Now, Policy);
        Assert.True(twoDays.VerificationBlocked);
    }

    [Fact]
    public void AHepaticFlaggedOrder_NeedsARecentLiverResult()
    {
        var recent = new HepaticFlagDto("ALT", 55m, "U/L", Now.AddDays(-10), true);
        var old = new HepaticFlagDto("Bilirubin", 12m, "µmol/L", Now.AddDays(-45), false);

        Assert.False(PatientParameterPolicy.Evaluate(Chart(hepatic: [recent, old]), false, true, Now, Policy).VerificationBlocked);
        Assert.True(PatientParameterPolicy.Evaluate(Chart(hepatic: [old]), false, true, Now, Policy).VerificationBlocked);
        Assert.True(PatientParameterPolicy.Evaluate(Chart(), false, true, Now, Policy).VerificationBlocked);
    }

    [Fact]
    public void TheHospitalsOwnLimits_Apply()
    {
        var lenient = new ParameterMaxAgeOptions { CreatinineDays = 10 };

        Assert.False(PatientParameterPolicy.Evaluate(Chart(creatinineAt: Now.AddDays(-4)), true, false, Now, lenient).VerificationBlocked);
    }
}

/// <summary>The gate on verification itself: fresh passes, stale blocks, the override records its reason.</summary>
public class VerificationParameterGateTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid(), GrantedPermissions = ["pharmacy:verification:perform"] };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private VerifyPharmacyOrderCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    private GetVerificationContextQueryHandler Context() =>
        new(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()));

    [Fact]
    public async Task FreshParameters_LetARenalFlaggedOrderBeVerified_AndTheContextShowsThem()
    {
        var world = await BuildWorldAsync(weightAgeDays: 2, creatinineAgeDays: 1);

        var context = await Context().Handle(new GetVerificationContextQuery(world.OrderId), CancellationToken.None);
        Assert.True(context.IsSuccess);
        Assert.False(context.Value.PatientParameters.VerificationBlocked);
        Assert.Equal(70m, context.Value.PatientParameters.WeightKg);
        Assert.Equal(7, context.Value.PatientParameters.Policy.WeightAdultDays);
        Assert.Equal(ParameterFreshness.Fresh, context.Value.PatientParameters.Parameters.Single(p => p.Kind == ParameterKind.Creatinine).Freshness);

        var result = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    [Fact]
    public async Task StaleParameters_BlockVerification_ButNotAClarificationOrARejection()
    {
        var world = await BuildWorldAsync(weightAgeDays: 2, creatinineAgeDays: 5);

        var blocked = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null), CancellationToken.None);

        Assert.True(blocked.IsFailure);
        Assert.Equal("PharmacyVerification.ParametersStale", blocked.FirstError.Code);
        Assert.Contains("5 days old", blocked.FirstError.Message);

        var clarification = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.ClarificationRequired, "Which dose?", false, null), CancellationToken.None);

        Assert.True(clarification.IsSuccess, clarification.IsFailure ? clarification.FirstError.Message : null);
    }

    [Fact]
    public async Task TheOverride_NeedsThePermissionAndAReason_AndRecordsBoth()
    {
        var world = await BuildWorldAsync(weightAgeDays: 2, creatinineAgeDays: 5);
        const string reason = "Nephrology reviewed today; repeat creatinine pending";

        // A reason without the permission is not enough.
        var noPermission = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null, OverrideStaleParameters: true, StaleParameterOverrideReason: reason),
            CancellationToken.None);
        Assert.Equal("PharmacyVerification.ParametersStale", noPermission.FirstError.Code);

        // The permission without a reason is not enough either.
        _currentUser.GrantedPermissions = ["pharmacy:verification:perform", VerifyPharmacyOrderCommand.OverrideStaleParametersPermissionCode];
        var noReason = await Handler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null, OverrideStaleParameters: true),
            CancellationToken.None);
        Assert.Equal("PharmacyVerification.ParametersStale", noReason.FirstError.Code);

        var command = new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null, OverrideStaleParameters: true, StaleParameterOverrideReason: reason);
        var overridden = await Handler().Handle(command, CancellationToken.None);

        Assert.True(overridden.IsSuccess, overridden.IsFailure ? overridden.FirstError.Message : null);
        Assert.Contains("STALE PARAMETER OVERRIDE", command.Summary);
        Assert.Contains(reason, command.Summary);

        _fixture.DbContext.ChangeTracker.Clear();
        var issue = await _fixture.DbContext.VerificationIssues.SingleAsync(i => i.PharmacyVerificationId == overridden.Value.Id);
        Assert.True(issue.IsOverridden);
        Assert.Equal(reason, issue.OverrideNotes);
        Assert.Contains("5 days old", issue.Detail);
        Assert.Equal(_currentUser.UserId, issue.OverriddenByUserId);
    }

    [Fact]
    public void TheOverrideReason_MustBeAReason()
    {
        var validator = new VerifyPharmacyOrderCommandValidator();
        var command = new VerifyPharmacyOrderCommand(Guid.NewGuid(), 1, VerificationOutcome.Verified, null, false, null, OverrideStaleParameters: true, StaleParameterOverrideReason: "ok");

        Assert.False(validator.Validate(command).IsValid);
        Assert.True(validator.Validate(command with { StaleParameterOverrideReason = "Nephrology reviewed today" }).IsValid);
        Assert.True(validator.Validate(command with { OverrideStaleParameters = false, StaleParameterOverrideReason = null }).IsValid);
    }

    private sealed record World(Guid OrderId, Guid PatientId);

    private async Task<World> BuildWorldAsync(int weightAgeDays, int creatinineAgeDays)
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

        db.VitalSigns.Add(VitalSigns.Create(patient.Id, encounter.Id, prescriber.Id, _clock.UtcNow.AddDays(-weightAgeDays), weightKg: 70m, heightCm: 175m));

        var labOrder = ClinicalOrder.Create(patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, prescriber.Id, "Renal panel", _clock.UtcNow.AddDays(-creatinineAgeDays));
        db.ClinicalOrders.Add(labOrder);
        var creatinine = LaboratoryResult.Create(
            patient.Id, labOrder.Id, LaboratoryDomain.Chemistry, "Creatinine", numericResult: 80m, unit: "µmol/L", resultedAt: _clock.UtcNow.AddDays(-creatinineAgeDays));
        creatinine.Verify(prescriber.Id, _clock.UtcNow.AddDays(-creatinineAgeDays));
        db.LaboratoryResults.Add(creatinine);

        var concept = MedicationConcept.Create("VANC-1G", "Vancomycin", catalogs.DoseFormId, catalogs.RouteId, requiresRenalAdjustment: true);
        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Vancomycin", "1 g", MedicationRoute.IV, "BD", new DateOnly(2026, 6, 1), prescriber.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Vancomycin 1 g", MedicationRoute.IV, new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, patient.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
