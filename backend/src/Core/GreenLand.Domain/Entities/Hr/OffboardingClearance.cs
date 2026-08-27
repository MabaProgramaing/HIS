using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One clearance area (spec §98) recorded against an <see cref="OffboardingCase"/> -- append-only child
/// rows the same shape as <see cref="DisciplinaryAction"/> under <see cref="DisciplinaryCase"/>. This entity
/// only knows Pending/Complete/Waived; the *real-data* check behind each area (no issued assets left, no
/// outstanding loan balance, ...) lives in the Application-layer command handler that calls
/// <see cref="Complete"/>, exactly this codebase's guard-then-fail convention -- a domain entity has no
/// database access to check another aggregate's live state itself.
/// </summary>
public sealed class OffboardingClearance : AuditableEntity
{
    public Guid OffboardingCaseId { get; private set; }

    public OffboardingClearanceArea Area { get; private set; }

    public OffboardingClearanceStatus Status { get; private set; }

    public string? Notes { get; private set; }

    public string? CompletedBy { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private OffboardingClearance()
    {
    }

    public static OffboardingClearance Create(Guid offboardingCaseId, OffboardingClearanceArea area)
    {
        if (offboardingCaseId == Guid.Empty)
            throw new ArgumentException("Offboarding case is required.", nameof(offboardingCaseId));

        return new OffboardingClearance
        {
            OffboardingCaseId = offboardingCaseId,
            Area = area,
            Status = OffboardingClearanceStatus.Pending
        };
    }

    public void Complete(string completedBy, string? notes, DateTimeOffset completedAt)
    {
        if (Status != OffboardingClearanceStatus.Pending)
            throw new InvalidOperationException("Only a pending clearance can be completed.");

        if (string.IsNullOrWhiteSpace(completedBy))
            throw new ArgumentException("Completed-by is required.", nameof(completedBy));

        Status = OffboardingClearanceStatus.Complete;
        CompletedBy = completedBy.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        CompletedAt = completedAt;
    }

    /// <summary>HR marks an area not applicable to this case (e.g. no assets were ever issued) rather than
    /// forcing a fabricated "Complete" through a real-data check that would otherwise never pass.</summary>
    public void Waive(string waivedBy, string reason, DateTimeOffset waivedAt)
    {
        if (Status != OffboardingClearanceStatus.Pending)
            throw new InvalidOperationException("Only a pending clearance can be waived.");

        if (string.IsNullOrWhiteSpace(waivedBy))
            throw new ArgumentException("Waived-by is required.", nameof(waivedBy));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A waiver reason is required.", nameof(reason));

        Status = OffboardingClearanceStatus.Waived;
        CompletedBy = waivedBy.Trim();
        Notes = reason.Trim();
        CompletedAt = waivedAt;
    }

    /// <summary>Still awaiting completion or waiver -- used by <see cref="OffboardingCase"/>'s
    /// close/advance-stage prechecks (the caller loads this, the case itself holds no reference).</summary>
    public bool IsOpen => Status == OffboardingClearanceStatus.Pending;
}
