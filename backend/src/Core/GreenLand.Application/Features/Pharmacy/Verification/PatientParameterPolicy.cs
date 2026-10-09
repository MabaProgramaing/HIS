using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Verification;

// ---- Patient parameters at verification (spec §20, §35; HIS-055) --------------------------------
//
// A pharmacist reviewing a renally cleared drug, a hepatically cleared one, or any order for a child
// needs the patient's weight, renal function and hepatic function in front of them -- and needs to
// know how old those numbers are. PreparationClinicalContext.IsFreshAt already stated the rule for a
// compounding batch; nothing supplied the maximum age, and nothing applied it to verification. The
// policy below is that maximum age, per parameter, from configuration; the reader pulls the chart's
// latest values; the evaluation says which are required for this order and whether any is missing
// or too old to verify against.

/// <summary>Configuration section <c>Pharmacy</c>.</summary>
public sealed class PharmacyOptions
{
    public const string SectionName = "Pharmacy";

    public ParameterMaxAgeOptions ParameterMaxAge { get; set; } = new();

    /// <summary>
    /// How long after finalization a dispense may still be reversed as a correction (HIS-056).
    /// Past this a mistake is handled as a return, which records what actually came back rather
    /// than pretending the dispense never happened.
    /// </summary>
    public int DispenseReversalWindowHours { get; set; } = 24;

    /// <summary>
    /// How far ahead an available lot counts as near expiry on the pharmacy worklist and in the
    /// availability panel (HIS-072, spec §9). Ninety days is the usual return-to-supplier window;
    /// HIS-073 adds the per-order rule (remaining shelf life against treatment duration).
    /// </summary>
    public int NearExpiryWorklistDays { get; set; } = 90;

    /// <summary>How long an order may sit in each board stage before it is late, per priority (HIS-062).</summary>
    public QueueSlaOptions QueueSla { get; set; } = new();

    /// <summary>
    /// How long a new order's first dose may take to reach the patient, per priority (spec §12;
    /// HIS-120). A whole journey rather than one board stage: verification to administration.
    /// </summary>
    public FirstDoseSlaOptions FirstDoseSla { get; set; } = new();

    /// <summary>
    /// How many refusals or misses on one order before a pharmacist should look at it (spec §27;
    /// HIS-094). Three is a pattern rather than an accident. Counted per order, because "this patient
    /// refuses things" is a conversation and "this order has been refused three times" is a
    /// prescribing question.
    /// </summary>
    public int DoseReviewThreshold { get; set; } = DoseReconciliation.BuiltInReviewThreshold;
}

/// <summary>
/// The queue board's stage SLAs (HIS-062): minutes an order may spend in a stage before its card
/// turns red, per priority. STAT is minutes, routine is hours; a hospital sets its own in
/// configuration. A stage with no figure is never late.
/// </summary>
public sealed class QueueSlaOptions
{
    public StageSlaMinutes Stat { get; set; } = new() { New = 5, Verifying = 10, Preparing = 15, Ready = 15 };

    public StageSlaMinutes Urgent { get; set; } = new() { New = 15, Verifying = 30, Preparing = 45, Ready = 60 };

    public StageSlaMinutes Routine { get; set; } = new() { New = 60, Verifying = 120, Preparing = 240, Ready = 480 };
}

/// <summary>Minutes from verification to administration before a first dose is late, per priority (spec §12; HIS-120).</summary>
public sealed class FirstDoseSlaOptions
{
    /// <summary>Null means this priority is never late — the same convention the queue board's stage SLAs use.</summary>
    public int? Stat { get; set; } = FirstDoseRules.BuiltInStatMinutes;

    public int? Urgent { get; set; } = FirstDoseRules.BuiltInUrgentMinutes;

    public int? Routine { get; set; } = FirstDoseRules.BuiltInRoutineMinutes;

    /// <summary>
    /// How long after a scheduled eMAR time a still-untouched dose counts as a gap. Same argument as
    /// HIS-094's window: wards give medicines in a round, and a worklist that starts chasing on the
    /// minute is one nobody opens.
    /// </summary>
    public int SilentGapWindowMinutes { get; set; } = 60;

    public int? For(OrderPriority priority) => priority switch
    {
        OrderPriority.Stat => Stat,
        OrderPriority.Urgent => Urgent,
        _ => Routine,
    };
}

/// <summary>Minutes allowed per board stage; null means no limit.</summary>
public sealed class StageSlaMinutes
{
    public int? New { get; set; }

    public int? Verifying { get; set; }

    public int? Preparing { get; set; }

    public int? Ready { get; set; }
}

/// <summary>
/// How old a parameter may be before verification refuses to lean on it. Days, per parameter; the
/// defaults are the task's (weight 7 days for an adult, 1 day for a child, creatinine 3 days) with
/// hepatic function at 30 days, which changes slowly. A hospital sets its own in configuration.
/// </summary>
public sealed class ParameterMaxAgeOptions
{
    public int WeightAdultDays { get; set; } = 7;

    public int WeightPaediatricDays { get; set; } = 1;

    public int CreatinineDays { get; set; } = 3;

    public int HepaticDays { get; set; } = 30;

    /// <summary>Below this age the paediatric rules apply: weight is required and must be a day old at most.</summary>
    public int PaediatricUnderYears { get; set; } = 18;
}

public enum ParameterKind
{
    Weight = 1,
    Height = 2,
    Creatinine = 3,
    HepaticFunction = 4,
}

public enum ParameterFreshness
{
    Fresh = 1,
    Stale = 2,
    Missing = 3,
}

/// <param name="Required">Whether this order's verification needs the parameter (renal / hepatic flag on the medication, or a child).</param>
public sealed record PatientParameterDto(
    ParameterKind Kind,
    decimal? Value,
    string? Unit,
    string? Source,
    DateTimeOffset? MeasuredAt,
    int MaxAgeDays,
    ParameterFreshness Freshness,
    bool Required);

public sealed record HepaticFlagDto(string TestName, decimal? Value, string? Unit, DateTimeOffset? ResultedAt, bool IsAbnormal);

/// <param name="EstimatedCreatinineClearanceMlMin">Renal function by the configured method, only when its inputs are present and fresh; null otherwise. An estimate for the pharmacist's eye, not a dose.</param>
/// <param name="RenalMethod">Which equation produced it. Cockcroft-Gault and CKD-EPI disagree by enough to change a dose, so the number is never shown without its method.</param>
/// <param name="VerificationBlocked">A required parameter is missing or stale.</param>
/// <param name="StaleOverrideAllowed">Whether this risk class lets a pharmacist sign past a stale parameter at all (HIS-088). False means refuse: get the number.</param>
public sealed record PatientParametersDto(
    int? AgeYears,
    bool IsPaediatric,
    string? BiologicalSex,
    decimal? WeightKg,
    decimal? HeightCm,
    decimal? BodySurfaceAreaM2,
    decimal? EstimatedCreatinineClearanceMlMin,
    IReadOnlyList<PatientParameterDto> Parameters,
    IReadOnlyList<HepaticFlagDto> HepaticFlags,
    bool VerificationBlocked,
    IReadOnlyList<string> BlockingReasons,
    ParameterMaxAgeOptions Policy,
    RenalFunctionMethod RenalMethod = RenalFunctionMethod.CockcroftGault,
    string? RenalMethodVersion = null,
    decimal? SerumCreatinineMgDl = null,
    decimal? ReportedClearanceMlMin = null,
    ParameterRiskClass RiskClass = ParameterRiskClass.Standard,
    bool StaleOverrideAllowed = true);

/// <summary>What the chart holds, before any policy is applied.</summary>
public sealed record ChartSnapshot(
    DateOnly? DateOfBirth,
    BiologicalSex? Sex,
    decimal? WeightKg,
    DateTimeOffset? WeightMeasuredAt,
    decimal? HeightCm,
    DateTimeOffset? HeightMeasuredAt,
    decimal? SerumCreatinine,
    string? SerumCreatinineUnit,
    DateTimeOffset? SerumCreatinineAt,
    decimal? ReportedClearanceMlMin,
    DateTimeOffset? ReportedClearanceAt,
    IReadOnlyList<HepaticFlagDto> HepaticResults);

public static class PatientParameterPolicy
{
    /// <summary>Lab names the chart reader recognises, matched case-insensitively on the result's test name.</summary>
    private static readonly string[] HepaticTestNames = ["ALT", "AST", "bilirubin", "alkaline phosphatase", "ALP", "GGT", "gamma"];

    public static PatientParametersDto Evaluate(
        ChartSnapshot chart,
        bool requiresRenalAdjustment,
        bool requiresHepaticAdjustment,
        DateTimeOffset now,
        ParameterMaxAgeOptions policy,
        RenalFunctionMethod renalMethod = RenalFunctionMethod.CockcroftGault,
        ParameterRiskClass riskClass = ParameterRiskClass.Standard,
        bool staleOverrideAllowed = true)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        int? age = chart.DateOfBirth is { } dob ? AgeYears(dob, today) : null;
        var paediatric = age is { } years && years < policy.PaediatricUnderYears;

        var weightMaxAge = paediatric ? policy.WeightPaediatricDays : policy.WeightAdultDays;
        var weightRequired = paediatric || requiresRenalAdjustment;

        var weight = Parameter(ParameterKind.Weight, chart.WeightKg, "kg", "Vital signs", chart.WeightMeasuredAt, weightMaxAge, weightRequired, now);
        var height = Parameter(ParameterKind.Height, chart.HeightCm, "cm", "Vital signs", chart.HeightMeasuredAt, weightMaxAge, false, now);

        // Renal function: a reported clearance (or eGFR) counts as the creatinine parameter when the
        // laboratory gives one; otherwise serum creatinine.
        var creatinine = chart.ReportedClearanceMlMin is not null
            ? Parameter(ParameterKind.Creatinine, chart.ReportedClearanceMlMin, "mL/min", "Laboratory (clearance)", chart.ReportedClearanceAt, policy.CreatinineDays, requiresRenalAdjustment, now)
            : Parameter(ParameterKind.Creatinine, chart.SerumCreatinine, chart.SerumCreatinineUnit, "Laboratory (serum creatinine)", chart.SerumCreatinineAt, policy.CreatinineDays, requiresRenalAdjustment, now);

        var latestHepatic = chart.HepaticResults.OrderByDescending(h => h.ResultedAt ?? DateTimeOffset.MinValue).FirstOrDefault();
        var hepatic = Parameter(ParameterKind.HepaticFunction, latestHepatic?.Value, latestHepatic?.Unit,
            latestHepatic is null ? null : $"Laboratory ({latestHepatic.TestName})", latestHepatic?.ResultedAt, policy.HepaticDays, requiresHepaticAdjustment, now);

        var parameters = new[] { weight, height, creatinine, hepatic };

        var reasons = parameters
            .Where(p => p.Required && p.Freshness != ParameterFreshness.Fresh)
            .Select(p => p.Freshness == ParameterFreshness.Missing
                ? $"{Describe(p.Kind)} is not on the chart."
                : $"{Describe(p.Kind)} is {(now - p.MeasuredAt!.Value).TotalDays:0} days old; the limit is {p.MaxAgeDays}.")
            .ToList();

        var bsa = DoseCalculationFormulas.BodySurfaceArea(chart.WeightKg, chart.HeightCm);

        var serumMgDl = DoseCalculationFormulas.ToMgPerDl(chart.SerumCreatinine, chart.SerumCreatinineUnit);
        var inputsFresh = weight.Freshness == ParameterFreshness.Fresh && creatinine.Freshness == ParameterFreshness.Fresh;

        // A laboratory's own clearance beats any estimate, and is the only answer where a facility
        // has configured that method. Otherwise the configured equation runs on fresh inputs or not
        // at all -- an estimate from a month-old creatinine is worse than no estimate, because it
        // looks like a measurement.
        var (renalValue, renalVersion) = renalMethod switch
        {
            RenalFunctionMethod.ReportedByLaboratory => (chart.ReportedClearanceMlMin, "Laboratory"),
            RenalFunctionMethod.CkdEpi2021 => (
                chart.ReportedClearanceMlMin
                ?? (inputsFresh ? DoseCalculationFormulas.CkdEpi2021(age, chart.Sex == BiologicalSex.Female, serumMgDl) : null),
                DoseCalculationFormulas.CkdEpi2021Version),
            _ => (
                chart.ReportedClearanceMlMin is not null
                    ? null
                    : inputsFresh ? DoseCalculationFormulas.CockcroftGault(age, chart.Sex == BiologicalSex.Female, chart.WeightKg, serumMgDl) : null,
                DoseCalculationFormulas.CockcroftGaultVersion),
        };

        return new PatientParametersDto(
            age,
            paediatric,
            chart.Sex?.ToString(),
            chart.WeightKg,
            chart.HeightCm,
            bsa,
            renalValue,
            parameters,
            chart.HepaticResults,
            reasons.Count > 0,
            reasons,
            policy,
            renalMethod,
            renalVersion,
            serumMgDl,
            chart.ReportedClearanceMlMin,
            riskClass,
            staleOverrideAllowed);
    }

    public static bool IsHepaticTest(string testName) =>
        HepaticTestNames.Any(name => testName.Contains(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsSerumCreatinine(string testName) =>
        testName.Contains("creatinine", StringComparison.OrdinalIgnoreCase)
        && !testName.Contains("clearance", StringComparison.OrdinalIgnoreCase)
        && !testName.Contains("urine", StringComparison.OrdinalIgnoreCase);

    public static bool IsReportedClearance(string testName) =>
        testName.Contains("clearance", StringComparison.OrdinalIgnoreCase)
        || testName.Contains("eGFR", StringComparison.OrdinalIgnoreCase)
        || testName.Equals("GFR", StringComparison.OrdinalIgnoreCase);

    private static PatientParameterDto Parameter(
        ParameterKind kind, decimal? value, string? unit, string? source, DateTimeOffset? measuredAt, int maxAgeDays, bool required, DateTimeOffset now)
    {
        var freshness = value is null
            ? ParameterFreshness.Missing
            : PreparationClinicalContext.IsFresh(measuredAt, now, TimeSpan.FromDays(maxAgeDays)) ? ParameterFreshness.Fresh : ParameterFreshness.Stale;

        return new PatientParameterDto(kind, value, unit, value is null ? null : source, measuredAt, maxAgeDays, freshness, required);
    }

    private static string Describe(ParameterKind kind) => kind switch
    {
        ParameterKind.Weight => "Weight",
        ParameterKind.Height => "Height",
        ParameterKind.Creatinine => "Renal function (creatinine)",
        ParameterKind.HepaticFunction => "Hepatic function",
        _ => kind.ToString(),
    };

    private static int AgeYears(DateOnly dateOfBirth, DateOnly today)
    {
        var years = today.Year - dateOfBirth.Year;
        if (today < dateOfBirth.AddYears(years))
            years--;
        return Math.Max(years, 0);
    }
}

/// <summary>The chart read for one patient: latest weight and height from vital signs, the renal and hepatic results from the final laboratory results.</summary>
public static class PatientParametersReader
{
    public static async Task<PatientParametersDto> ReadAsync(
        IApplicationDbContext dbContext,
        Guid patientId,
        bool requiresRenalAdjustment,
        bool requiresHepaticAdjustment,
        DateTimeOffset now,
        ParameterMaxAgeOptions policy,
        CancellationToken cancellationToken,
        RenalFunctionMethod renalMethod = RenalFunctionMethod.CockcroftGault,
        ParameterRiskClass riskClass = ParameterRiskClass.Standard,
        bool staleOverrideAllowed = true)
    {
        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == patientId)
            .Select(p => new { p.DateOfBirth, p.BiologicalSex })
            .FirstOrDefaultAsync(cancellationToken);

        // Materialised before ordering: SQLite cannot ORDER BY a DateTimeOffset (the compounding reader does the same).
        var vitals = await dbContext.VitalSigns.AsNoTracking()
            .Where(v => v.PatientId == patientId && (v.WeightKg != null || v.HeightCm != null) && v.EnteredInErrorAt == null)
            .Select(v => new { v.WeightKg, v.HeightCm, v.RecordedAt })
            .ToListAsync(cancellationToken);

        var latestWeight = vitals.Where(v => v.WeightKg != null).OrderByDescending(v => v.RecordedAt).FirstOrDefault();
        var latestHeight = vitals.Where(v => v.HeightCm != null).OrderByDescending(v => v.RecordedAt).FirstOrDefault();

        var labs = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(r => r.PatientId == patientId && r.Status == LaboratoryResultStatus.Final && r.NumericResult != null)
            .Select(r => new { r.TestName, r.NumericResult, r.Unit, r.ResultedAt, r.AbnormalFlag })
            .ToListAsync(cancellationToken);

        var creatinine = labs.Where(l => PatientParameterPolicy.IsSerumCreatinine(l.TestName))
            .OrderByDescending(l => l.ResultedAt ?? DateTimeOffset.MinValue).FirstOrDefault();
        var clearance = labs.Where(l => PatientParameterPolicy.IsReportedClearance(l.TestName))
            .OrderByDescending(l => l.ResultedAt ?? DateTimeOffset.MinValue).FirstOrDefault();

        // The latest result of each hepatic test, so the card shows one ALT, one AST, one bilirubin.
        var hepatic = labs.Where(l => PatientParameterPolicy.IsHepaticTest(l.TestName))
            .GroupBy(l => l.TestName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(l => l.ResultedAt ?? DateTimeOffset.MinValue).First())
            .Select(l => new HepaticFlagDto(l.TestName, l.NumericResult, l.Unit, l.ResultedAt, l.AbnormalFlag))
            .OrderBy(h => h.TestName)
            .ToList();

        var snapshot = new ChartSnapshot(
            patient?.DateOfBirth,
            patient?.BiologicalSex,
            latestWeight?.WeightKg,
            latestWeight?.RecordedAt,
            latestHeight?.HeightCm,
            latestHeight?.RecordedAt,
            creatinine?.NumericResult,
            creatinine?.Unit,
            creatinine?.ResultedAt,
            clearance?.NumericResult,
            clearance?.ResultedAt,
            hepatic);

        return PatientParameterPolicy.Evaluate(
            snapshot, requiresRenalAdjustment, requiresHepaticAdjustment, now, policy,
            renalMethod, riskClass, staleOverrideAllowed);
    }
}
