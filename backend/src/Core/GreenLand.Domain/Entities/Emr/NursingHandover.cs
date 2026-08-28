using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One patient's handover from one nursing shift to the next (spec §37).
///
/// Handover is the moment care is actually transferred, and until now it lived in notes written for
/// another purpose. It is modelled as SBAR because that is what nurses are trained to give and to
/// listen for, and it is <em>acknowledged</em> rather than merely written: the record is not
/// complete until the incoming nurse says they received it. Once acknowledged the four narrative
/// fields are frozen, because a handover that can be edited after the fact is not a handover.
/// </summary>
public sealed class NursingHandover : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? AdmissionId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? WardId { get; private set; }

    public DateOnly ShiftDate { get; private set; }

    public NursingShift Shift { get; private set; }

    /// <summary>Why the patient is here and what is happening right now.</summary>
    public string Situation { get; private set; } = null!;

    /// <summary>The relevant history that makes the situation make sense.</summary>
    public string? Background { get; private set; }

    /// <summary>What the outgoing nurse thinks is going on.</summary>
    public string? Assessment { get; private set; }

    /// <summary>What the incoming nurse is being asked to do.</summary>
    public string? Recommendation { get; private set; }

    /// <summary>The things that must not be missed on this shift -- the reason a handover exists.</summary>
    public string? WatchItems { get; private set; }

    public Guid OutgoingNurseId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public Guid? AcknowledgedBy { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public bool IsAcknowledged => AcknowledgedAt is not null;

    private NursingHandover()
    {
    }

    public static NursingHandover Create(
        Guid patientId,
        DateOnly shiftDate,
        NursingShift shift,
        string situation,
        Guid outgoingNurseId,
        DateTimeOffset recordedAt,
        Guid? admissionId = null,
        Guid? encounterId = null,
        Guid? wardId = null,
        string? background = null,
        string? assessment = null,
        string? recommendation = null,
        string? watchItems = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(situation))
            throw new ArgumentException("Situation is required -- a handover with no situation says nothing.", nameof(situation));

        if (outgoingNurseId == Guid.Empty)
            throw new ArgumentException("Outgoing nurse is required.", nameof(outgoingNurseId));

        return new NursingHandover
        {
            PatientId = patientId,
            AdmissionId = admissionId,
            EncounterId = encounterId,
            WardId = wardId,
            ShiftDate = shiftDate,
            Shift = shift,
            Situation = situation.Trim(),
            Background = Normalize(background),
            Assessment = Normalize(assessment),
            Recommendation = Normalize(recommendation),
            WatchItems = Normalize(watchItems),
            OutgoingNurseId = outgoingNurseId,
            RecordedAt = recordedAt,
        };
    }

    public void Update(string situation, string? background, string? assessment, string? recommendation, string? watchItems)
    {
        EnsureNotAcknowledged();

        if (string.IsNullOrWhiteSpace(situation))
            throw new ArgumentException("Situation is required.", nameof(situation));

        Situation = situation.Trim();
        Background = Normalize(background);
        Assessment = Normalize(assessment);
        Recommendation = Normalize(recommendation);
        WatchItems = Normalize(watchItems);
    }

    /// <summary>The incoming nurse confirms they received it. This is what closes the loop.</summary>
    public void Acknowledge(Guid incomingNurseId, DateTimeOffset acknowledgedAt)
    {
        EnsureNotAcknowledged();

        if (incomingNurseId == Guid.Empty)
            throw new ArgumentException("Incoming nurse is required.", nameof(incomingNurseId));

        AcknowledgedBy = incomingNurseId;
        AcknowledgedAt = acknowledgedAt;
    }

    private void EnsureNotAcknowledged()
    {
        if (IsAcknowledged)
            throw new InvalidOperationException("An acknowledged handover cannot be changed.");
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
