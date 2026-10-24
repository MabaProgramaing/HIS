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

    /// <summary>
    /// Free-text booking reference from before follow-ups were linked to appointments. Kept, read-only, so
    /// old follow-ups still show what was written; new bookings use <see cref="AppointmentId"/>.
    /// </summary>
    public string? AppointmentReference { get; private set; }

    /// <summary>The appointment booked for this follow-up; set while it is <see cref="FollowUpStatus.Scheduled"/>.</summary>
    public Guid? AppointmentId { get; private set; }

    public FollowUpStatus Status { get; private set; }

    /// <summary>
    /// The standardized outcome measures (<see cref="OutcomeInstruments"/> codes, comma-separated) to take at
    /// this follow-up, e.g. "BERG,TUG". Null when none are asked for.
    /// </summary>
    public string? RequiredOutcomeInstrumentCodes { get; private set; }

    public IReadOnlyList<string> RequiredOutcomeInstruments =>
        RequiredOutcomeInstrumentCodes?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];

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

    /// <summary>Asks for these outcome measures at the follow-up (replacing any asked before); empty asks for none.</summary>
    public void RequireOutcomeMeasures(IEnumerable<string> instrumentCodes)
    {
        EnsureOpen();

        var codes = new List<string>();
        foreach (var code in instrumentCodes)
        {
            var instrument = OutcomeInstruments.Find(code)
                ?? throw new ArgumentException($"'{code}' is not an outcome instrument.", nameof(instrumentCodes));

            if (!codes.Contains(instrument.Code))
                codes.Add(instrument.Code);
        }

        RequiredOutcomeInstrumentCodes = codes.Count == 0 ? null : string.Join(',', codes);
    }

    /// <summary>An appointment was booked for this follow-up.</summary>
    public void LinkAppointment(Guid appointmentId)
    {
        EnsureOpen();

        if (appointmentId == Guid.Empty)
            throw new ArgumentException("An appointment is required.", nameof(appointmentId));

        Status = FollowUpStatus.Scheduled;
        AppointmentId = appointmentId;
    }

    /// <summary>
    /// The linked appointment was cancelled or missed: the follow-up is still owed, so it goes back to
    /// planned and shows up again for booking.
    /// </summary>
    public void ReleaseAppointment()
    {
        if (Status != FollowUpStatus.Scheduled)
            return;

        Status = FollowUpStatus.Planned;
        AppointmentId = null;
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
