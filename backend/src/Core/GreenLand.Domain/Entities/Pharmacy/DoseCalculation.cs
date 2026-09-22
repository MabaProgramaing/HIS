using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How renal function was estimated (spec §20; HIS-088). Which method a hospital uses is a local
/// decision — Cockcroft-Gault is what most drug-dosing references are written against, CKD-EPI is
/// what most laboratories now report — and the two disagree enough to change a dose, so the record
/// has to say which one produced the number it is holding.
/// </summary>
public enum RenalFunctionMethod
{
    CockcroftGault = 1,

    /// <summary>The 2021 race-free CKD-EPI creatinine equation.</summary>
    CkdEpi2021 = 2,

    /// <summary>The laboratory reported a clearance or eGFR itself; pharmacy estimated nothing.</summary>
    ReportedByLaboratory = 3,
}

/// <summary>What the dose worked out at, beside what the rule allowed.</summary>
public readonly record struct DoseCheckResult(
    DoseCheckOutcome Outcome,
    decimal? PerKg,
    decimal? PerKgPerDay,
    decimal? PerBsa);

/// <summary>What a dose check concluded (spec §20).</summary>
public enum DoseCheckOutcome
{
    /// <summary>No limit applies -- an adult order, or no dose rule for this medicine.</summary>
    NotApplicable = 0,

    Within = 1,

    Exceeded = 2,

    /// <summary>A limit applies but something needed to check it is missing or too old.</summary>
    CannotEvaluate = 3,
}

/// <summary>
/// One dose-safety calculation, kept (spec §20 "auditable calculation record"; HIS-088).
///
/// The point of storing it is that the arithmetic is only half the answer. A creatinine clearance is
/// worth nothing without the weight and creatinine it came from, the method that produced it and the
/// moment it was true — and a year later, when somebody asks why a dose was reduced, "the system
/// calculated 38 mL/min" is not an answer unless the inputs are beside it.
/// </summary>
public sealed class DoseCalculation : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    /// <summary>The signature this calculation informed, once one exists.</summary>
    public Guid? PharmacyVerificationId { get; private set; }

    public Guid PatientId { get; private set; }

    public DateTimeOffset CalculatedAt { get; private set; }

    public Guid CalculatedByUserId { get; private set; }

    // ---- The inputs, as they stood ----------------------------------------------------------

    public int? AgeYears { get; private set; }

    public string? BiologicalSex { get; private set; }

    public decimal? WeightKg { get; private set; }

    public decimal? HeightCm { get; private set; }

    /// <summary>Serum creatinine normalised to mg/dL, whatever unit the laboratory reported.</summary>
    public decimal? SerumCreatinineMgDl { get; private set; }

    public decimal? BodySurfaceAreaM2 { get; private set; }

    /// <summary>Whether every input the renal estimate leaned on was inside the freshness policy.</summary>
    public bool InputsFresh { get; private set; }

    // ---- Renal function -----------------------------------------------------------------------

    public RenalFunctionMethod? RenalMethod { get; private set; }

    /// <summary>The formula's own published version, e.g. <c>1976</c> or <c>2021</c>.</summary>
    public string? RenalMethodVersion { get; private set; }

    public decimal? RenalFunctionMlMin { get; private set; }

    // ---- Paediatric limits ----------------------------------------------------------------------

    public decimal? DosePerKg { get; private set; }

    public decimal? MaxDosePerKg { get; private set; }

    public decimal? DosePerKgPerDay { get; private set; }

    public decimal? MaxDosePerKgPerDay { get; private set; }

    public decimal? MaxSingleDose { get; private set; }

    public decimal? DosePerBsa { get; private set; }

    public decimal? MaxDosePerBsa { get; private set; }

    public DoseCheckOutcome PaediatricOutcome { get; private set; }

    // ---- Infusion -------------------------------------------------------------------------------

    public decimal? ConcentrationMgPerMl { get; private set; }

    public decimal? TotalVolumeMl { get; private set; }

    public int? DurationMinutes { get; private set; }

    public decimal? RateMlPerHour { get; private set; }

    public string? Notes { get; private set; }

    private DoseCalculation()
    {
    }

    public static DoseCalculation Create(
        Guid pharmacyOrderId,
        Guid patientId,
        Guid calculatedByUserId,
        DateTimeOffset calculatedAt,
        bool inputsFresh)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (calculatedByUserId == Guid.Empty)
            throw new ArgumentException("A calculating user is required.", nameof(calculatedByUserId));

        return new DoseCalculation
        {
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            CalculatedByUserId = calculatedByUserId,
            CalculatedAt = calculatedAt,
            InputsFresh = inputsFresh,
            PaediatricOutcome = DoseCheckOutcome.NotApplicable,
        };
    }

    public void RecordInputs(
        int? ageYears,
        string? biologicalSex,
        decimal? weightKg,
        decimal? heightCm,
        decimal? serumCreatinineMgDl,
        decimal? bodySurfaceAreaM2)
    {
        AgeYears = ageYears;
        BiologicalSex = string.IsNullOrWhiteSpace(biologicalSex) ? null : biologicalSex.Trim();
        WeightKg = weightKg;
        HeightCm = heightCm;
        SerumCreatinineMgDl = serumCreatinineMgDl;
        BodySurfaceAreaM2 = bodySurfaceAreaM2;
    }

    /// <summary>Records the renal estimate with the method and version that produced it.</summary>
    public void RecordRenalFunction(RenalFunctionMethod method, string methodVersion, decimal? mlPerMin)
    {
        if (string.IsNullOrWhiteSpace(methodVersion))
            throw new ArgumentException("A method version is required.", nameof(methodVersion));

        RenalMethod = method;
        RenalMethodVersion = methodVersion.Trim();
        RenalFunctionMlMin = mlPerMin;
    }

    public void RecordPaediatricCheck(
        DoseCheckOutcome outcome,
        decimal? dosePerKg,
        decimal? maxDosePerKg,
        decimal? dosePerKgPerDay,
        decimal? maxDosePerKgPerDay,
        decimal? maxSingleDose,
        decimal? dosePerBsa = null,
        decimal? maxDosePerBsa = null)
    {
        PaediatricOutcome = outcome;
        DosePerKg = dosePerKg;
        MaxDosePerKg = maxDosePerKg;
        DosePerKgPerDay = dosePerKgPerDay;
        MaxDosePerKgPerDay = maxDosePerKgPerDay;
        MaxSingleDose = maxSingleDose;
        DosePerBsa = dosePerBsa;
        MaxDosePerBsa = maxDosePerBsa;
    }

    public void RecordInfusion(decimal? concentrationMgPerMl, decimal? totalVolumeMl, int? durationMinutes, decimal? rateMlPerHour)
    {
        ConcentrationMgPerMl = concentrationMgPerMl;
        TotalVolumeMl = totalVolumeMl;
        DurationMinutes = durationMinutes;
        RateMlPerHour = rateMlPerHour;
    }

    /// <summary>Ties the calculation to the signature it informed.</summary>
    public void AttachToVerification(Guid pharmacyVerificationId) => PharmacyVerificationId = pharmacyVerificationId;

    public void SetNotes(string? notes) => Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
}

/// <summary>
/// The dose-safety arithmetic (spec §20; HIS-088), as pure functions.
///
/// Kept out of any handler so each formula can be tested against its published vectors, and so the
/// counter screen and the server cannot disagree about a number a dose depends on.
/// </summary>
public static class DoseCalculationFormulas
{
    public const string CockcroftGaultVersion = "1976";

    public const string CkdEpi2021Version = "2021";

    /// <summary>Serum creatinine in mg/dL, whatever the laboratory reported it in.</summary>
    public static decimal? ToMgPerDl(decimal? value, string? unit)
    {
        if (value is not { } reading || reading <= 0)
            return null;

        // µmol/L is the other common report; 88.4 µmol/L is 1 mg/dL.
        return unit is not null && unit.Contains("mol", StringComparison.OrdinalIgnoreCase)
            ? Math.Round(reading / 88.4m, 3)
            : reading;
    }

    /// <summary>
    /// Cockcroft-Gault (1976), in mL/min. What most drug-dosing references are written against, which
    /// is why it survives despite being an estimate of an estimate.
    /// </summary>
    public static decimal? CockcroftGault(int? ageYears, bool? isFemale, decimal? weightKg, decimal? creatinineMgDl)
    {
        if (ageYears is not { } age || isFemale is not { } female
            || weightKg is not { } weight || creatinineMgDl is not { } creatinine
            || age <= 0 || weight <= 0 || creatinine <= 0)
        {
            return null;
        }

        var clearance = (140 - age) * weight / (72m * creatinine);

        if (female)
            clearance *= 0.85m;

        return Math.Round(clearance, 1);
    }

    /// <summary>
    /// The 2021 race-free CKD-EPI creatinine equation, in mL/min/1.73 m². What most laboratories now
    /// report. Deliberately not interchangeable with Cockcroft-Gault: the two disagree by enough to
    /// change a dose, which is exactly why the record says which was used.
    /// </summary>
    public static decimal? CkdEpi2021(int? ageYears, bool? isFemale, decimal? creatinineMgDl)
    {
        if (ageYears is not { } age || isFemale is not { } female || creatinineMgDl is not { } creatinine
            || age <= 0 || creatinine <= 0)
        {
            return null;
        }

        var kappa = female ? 0.7d : 0.9d;
        var alpha = female ? -0.241d : -0.302d;
        var scr = (double)creatinine;

        var minRatio = Math.Min(scr / kappa, 1d);
        var maxRatio = Math.Max(scr / kappa, 1d);

        var egfr = 142d
                   * Math.Pow(minRatio, alpha)
                   * Math.Pow(maxRatio, -1.200d)
                   * Math.Pow(0.9938d, age)
                   * (female ? 1.012d : 1d);

        return Math.Round((decimal)egfr, 1);
    }

    /// <summary>Body surface area by the Mosteller formula, in m². Square root of (cm × kg ÷ 3600).</summary>
    public static decimal? BodySurfaceArea(decimal? weightKg, decimal? heightCm)
    {
        if (weightKg is not { } weight || heightCm is not { } height || weight <= 0 || height <= 0)
            return null;

        return Math.Round((decimal)Math.Sqrt((double)(weight * height) / 3600d), 2);
    }

    /// <summary>
    /// The infusion rate the pump needs: total volume over the ordered duration, in mL/hour. The
    /// arithmetic is trivial and is exactly the arithmetic people get wrong at three in the morning,
    /// which is the argument for the system doing it.
    /// </summary>
    public static decimal? RateMlPerHour(decimal? totalVolumeMl, int? durationMinutes)
    {
        if (totalVolumeMl is not { } volume || durationMinutes is not { } minutes || volume <= 0 || minutes <= 0)
            return null;

        return Math.Round(volume * 60m / minutes, 2);
    }

    /// <summary>The concentration a made-up bag actually carries, in mg/mL.</summary>
    public static decimal? ConcentrationMgPerMl(decimal? doseMg, decimal? totalVolumeMl)
    {
        if (doseMg is not { } dose || totalVolumeMl is not { } volume || dose <= 0 || volume <= 0)
            return null;

        return Math.Round(dose / volume, 3);
    }

    /// <summary>
    /// The paediatric check (spec §20): this dose per kilogram, the day's total per kilogram, and the
    /// absolute ceiling. Any one of the three being exceeded is an exceedance — a dose can be
    /// reasonable per kilogram and still wrong four times a day.
    /// </summary>
    public static DoseCheckResult PaediatricCheck(
        decimal? doseMg,
        decimal? weightKg,
        // Decimal, not int (HIS-105): a weekly frequency is 1/7 of a day's worth, and rounding that
        // up to 1 would overstate the day's total sevenfold. Being wrong in the "safe" direction
        // still means a limit that fires on every weekly order, which is a limit nobody reads.
        decimal? dosesPerDay,
        decimal? maxPerKg,
        decimal? maxPerKgPerDay,
        decimal? maxSingleDose,
        decimal? bodySurfaceAreaM2 = null,
        decimal? maxPerBsa = null)
    {
        if (maxPerKg is null && maxPerKgPerDay is null && maxSingleDose is null && maxPerBsa is null)
            return new DoseCheckResult(DoseCheckOutcome.NotApplicable, null, null, null);

        if (doseMg is not { } dose || dose <= 0)
            return new DoseCheckResult(DoseCheckOutcome.CannotEvaluate, null, null, null);

        var perKg = weightKg is { } weight && weight > 0 ? Math.Round(dose / weight, 3) : (decimal?)null;
        var perKgPerDay = perKg is { } value && dosesPerDay is { } perDay && perDay > 0
            ? Math.Round(value * perDay, 3)
            : (decimal?)null;
        var perBsa = bodySurfaceAreaM2 is { } bsa && bsa > 0 ? Math.Round(dose / bsa, 3) : (decimal?)null;

        // A limit with no input to check it against is the case worth being loud about: it is the one
        // that looks evaluated and is not.
        if ((maxPerKg is not null && perKg is null)
            || (maxPerKgPerDay is not null && perKgPerDay is null)
            || (maxPerBsa is not null && perBsa is null))
        {
            return new DoseCheckResult(DoseCheckOutcome.CannotEvaluate, perKg, perKgPerDay, perBsa);
        }

        var exceeded = (maxPerKg is { } limitPerKg && perKg is { } actualPerKg && actualPerKg > limitPerKg)
                       || (maxPerKgPerDay is { } limitPerDay && perKgPerDay is { } actualPerDay && actualPerDay > limitPerDay)
                       || (maxPerBsa is { } limitPerBsa && perBsa is { } actualPerBsa && actualPerBsa > limitPerBsa)
                       || (maxSingleDose is { } ceiling && dose > ceiling);

        return new DoseCheckResult(
            exceeded ? DoseCheckOutcome.Exceeded : DoseCheckOutcome.Within, perKg, perKgPerDay, perBsa);
    }
}
