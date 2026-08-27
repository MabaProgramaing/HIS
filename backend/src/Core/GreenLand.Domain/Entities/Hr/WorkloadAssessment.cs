using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One org unit's recorded workload for one period (spec §87) -- e.g. "ICU, Jan 2027: PatientVolume 120,
/// BedOccupancy 18, NursingHours 640." Each metric column is nullable and independent: an org unit only
/// ever needs the metrics its <see cref="StaffingStandard"/> rows actually key off, so most rows leave most
/// columns null rather than forcing every dimension to be captured every period.
/// </summary>
public sealed class WorkloadAssessment : AuditableEntity
{
    public Guid OrgUnitId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public decimal? PatientVolume { get; private set; }

    public decimal? BedOccupancy { get; private set; }

    public decimal? Admissions { get; private set; }

    public decimal? ErVisits { get; private set; }

    public decimal? Surgeries { get; private set; }

    public decimal? Procedures { get; private set; }

    public decimal? LabTests { get; private set; }

    public decimal? ImagingStudies { get; private set; }

    public decimal? NursingHours { get; private set; }

    public decimal? PatientAcuityScore { get; private set; }

    public decimal? ServiceDemandIndex { get; private set; }

    public string? Notes { get; private set; }

    private WorkloadAssessment()
    {
    }

    public static WorkloadAssessment Create(
        Guid orgUnitId,
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal? patientVolume,
        decimal? bedOccupancy,
        decimal? admissions,
        decimal? erVisits,
        decimal? surgeries,
        decimal? procedures,
        decimal? labTests,
        decimal? imagingStudies,
        decimal? nursingHours,
        decimal? patientAcuityScore,
        decimal? serviceDemandIndex,
        string? notes)
    {
        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (periodEnd < periodStart)
            throw new ArgumentException("Period end cannot be before the period start.", nameof(periodEnd));

        var assessment = new WorkloadAssessment
        {
            OrgUnitId = orgUnitId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd
        };

        assessment.SetMetrics(
            patientVolume, bedOccupancy, admissions, erVisits, surgeries, procedures, labTests, imagingStudies,
            nursingHours, patientAcuityScore, serviceDemandIndex, notes);

        return assessment;
    }

    public void SetMetrics(
        decimal? patientVolume,
        decimal? bedOccupancy,
        decimal? admissions,
        decimal? erVisits,
        decimal? surgeries,
        decimal? procedures,
        decimal? labTests,
        decimal? imagingStudies,
        decimal? nursingHours,
        decimal? patientAcuityScore,
        decimal? serviceDemandIndex,
        string? notes)
    {
        foreach (var value in new[]
                 {
                     patientVolume, bedOccupancy, admissions, erVisits, surgeries, procedures, labTests,
                     imagingStudies, nursingHours, patientAcuityScore, serviceDemandIndex
                 })
        {
            if (value is < 0)
                throw new ArgumentException("Workload metric values cannot be negative.");
        }

        PatientVolume = patientVolume;
        BedOccupancy = bedOccupancy;
        Admissions = admissions;
        ErVisits = erVisits;
        Surgeries = surgeries;
        Procedures = procedures;
        LabTests = labTests;
        ImagingStudies = imagingStudies;
        NursingHours = nursingHours;
        PatientAcuityScore = patientAcuityScore;
        ServiceDemandIndex = serviceDemandIndex;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>Reads the metric value matching <paramref name="metricType"/> -- the single indirection <see cref="StaffingStandard"/>-driven required-headcount computations need to go from "which metric does this standard key off" to "what was actually recorded this period."</summary>
    public decimal? GetMetricValue(WorkloadMetricType metricType) => metricType switch
    {
        WorkloadMetricType.PatientVolume => PatientVolume,
        WorkloadMetricType.BedOccupancy => BedOccupancy,
        WorkloadMetricType.Admissions => Admissions,
        WorkloadMetricType.ErVisits => ErVisits,
        WorkloadMetricType.Surgeries => Surgeries,
        WorkloadMetricType.Procedures => Procedures,
        WorkloadMetricType.LabTests => LabTests,
        WorkloadMetricType.ImagingStudies => ImagingStudies,
        WorkloadMetricType.NursingHours => NursingHours,
        WorkloadMetricType.PatientAcuity => PatientAcuityScore,
        WorkloadMetricType.ServiceDemand => ServiceDemandIndex,
        _ => null
    };
}
