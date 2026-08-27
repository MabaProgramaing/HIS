using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Planned follow-up after an encounter/discharge (spec §59).</summary>
public sealed class FollowUp : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>Coded specialty ("specialty" catalog, policy §16); <see cref="Specialty"/> keeps the text snapshot.</summary>
    public Guid? SpecialtyItemId { get; private set; }

    public string Specialty { get; private set; } = null!;

    public DateOnly RecommendedDate { get; private set; }

    public Guid? ResponsibleProviderId { get; private set; }

    public string? Reason { get; private set; }

    public string? Instructions { get; private set; }

    public string? AppointmentReference { get; private set; }

    public FollowUpStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private FollowUp()
    {
    }

    public static FollowUp Create(
        Guid patientId,
        string specialty,
        DateOnly recommendedDate,
        Guid? specialtyItemId = null,
        Guid? encounterId = null,
        Guid? responsibleProviderId = null,
        string? reason = null,
        string? instructions = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(specialty))
            throw new ArgumentException("Specialty is required.", nameof(specialty));

        return new FollowUp
        {
            PatientId = patientId,
            EncounterId = encounterId,
            SpecialtyItemId = specialtyItemId,
            Specialty = specialty.Trim(),
            RecommendedDate = recommendedDate,
            ResponsibleProviderId = responsibleProviderId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(),
            Status = FollowUpStatus.Planned,
        };
    }

    public void Schedule(string appointmentReference)
    {
        EnsureOpen();

        if (string.IsNullOrWhiteSpace(appointmentReference))
            throw new ArgumentException("An appointment reference is required.", nameof(appointmentReference));

        Status = FollowUpStatus.Scheduled;
        AppointmentReference = appointmentReference.Trim();
    }

    public void Complete(DateTimeOffset completedAt)
    {
        EnsureOpen();

        Status = FollowUpStatus.Completed;
        CompletedAt = completedAt;
    }

    public void Cancel()
    {
        EnsureOpen();
        Status = FollowUpStatus.Cancelled;
    }

    private void EnsureOpen()
    {
        if (Status is FollowUpStatus.Completed or FollowUpStatus.Cancelled)
            throw new InvalidOperationException($"A follow-up in status '{Status}' cannot be changed.");
    }
}
