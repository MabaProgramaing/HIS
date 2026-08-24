using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Pathology report (spec §41). Once Final, corrections are additive via PathologyReportAmendment
/// child rows -- same immutable-once-finalized-plus-additive-amendment pattern as ClinicalNote;
/// Amend() only updates this report's own status, the amendment row itself is created by the
/// command handler (see AmendClinicalNoteCommandHandler for the established precedent).
/// </summary>
public sealed class PathologyReport : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? ClinicalOrderId { get; private set; }

    public string SpecimenDescription { get; private set; } = null!;

    public DateTimeOffset? CollectedAt { get; private set; }

    public string? GrossDescription { get; private set; }

    public string? MicroscopicDescription { get; private set; }

    public string? Diagnosis { get; private set; }

    public string? FinalInterpretation { get; private set; }

    public Guid? PathologistId { get; private set; }

    public PathologyReportStatus Status { get; private set; }

    public DateTimeOffset? ReportedAt { get; private set; }

    private PathologyReport()
    {
    }

    public static PathologyReport Create(
        Guid patientId,
        string specimenDescription,
        Guid? clinicalOrderId = null,
        DateTimeOffset? collectedAt = null,
        string? grossDescription = null,
        string? microscopicDescription = null,
        string? diagnosis = null,
        string? finalInterpretation = null,
        Guid? pathologistId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(specimenDescription))
            throw new ArgumentException("Specimen description is required.", nameof(specimenDescription));

        var report = new PathologyReport
        {
            PatientId = patientId,
            ClinicalOrderId = clinicalOrderId,
            SpecimenDescription = specimenDescription.Trim(),
            CollectedAt = collectedAt,
            GrossDescription = string.IsNullOrWhiteSpace(grossDescription) ? null : grossDescription.Trim(),
            MicroscopicDescription = string.IsNullOrWhiteSpace(microscopicDescription) ? null : microscopicDescription.Trim(),
            Diagnosis = string.IsNullOrWhiteSpace(diagnosis) ? null : diagnosis.Trim(),
            FinalInterpretation = string.IsNullOrWhiteSpace(finalInterpretation) ? null : finalInterpretation.Trim(),
            PathologistId = pathologistId,
            Status = PathologyReportStatus.Preliminary,
        };

        report.AddDomainEvent(new PathologyReportRecordedDomainEvent(report.Id, report.PatientId, report.SpecimenDescription));

        return report;
    }

    public void Finalize(Guid pathologistId, string diagnosis, string? finalInterpretation, DateTimeOffset reportedAt)
    {
        if (Status != PathologyReportStatus.Preliminary)
            throw new InvalidOperationException($"Only a Preliminary report can be finalized (current status: '{Status}').");

        if (string.IsNullOrWhiteSpace(diagnosis))
            throw new ArgumentException("Diagnosis is required to finalize a pathology report.", nameof(diagnosis));

        PathologistId = pathologistId;
        Diagnosis = diagnosis.Trim();
        FinalInterpretation = string.IsNullOrWhiteSpace(finalInterpretation) ? null : finalInterpretation.Trim();
        ReportedAt = reportedAt;
        Status = PathologyReportStatus.Final;
    }

    public void Amend()
    {
        if (Status != PathologyReportStatus.Final && Status != PathologyReportStatus.Amended)
            throw new InvalidOperationException($"Cannot amend a report in '{Status}' status; it must be finalized first.");

        Status = PathologyReportStatus.Amended;

        AddDomainEvent(new PathologyReportAmendedDomainEvent(Id, PatientId));
    }
}
