using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One append-only progress-over-time entry for a <see cref="PerformanceGoal"/> (spec §67) --
/// mirroring <see cref="CompetencyAssessment"/>'s append-only-event shape. No update/delete method exists
/// by design; a correction is a new entry, never an edit to history.</summary>
public sealed class GoalProgressUpdate : AuditableEntity
{
    public Guid GoalId { get; private set; }

    public decimal ProgressPercent { get; private set; }

    public string? Evidence { get; private set; }

    public Guid UpdatedById { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    private GoalProgressUpdate()
    {
    }

    public static GoalProgressUpdate Create(Guid goalId, decimal progressPercent, string? evidence, Guid updatedById, DateTimeOffset recordedAt)
    {
        if (goalId == Guid.Empty)
            throw new ArgumentException("Goal is required.", nameof(goalId));

        if (progressPercent is < 0 or > 100)
            throw new ArgumentException("Progress must be between 0 and 100.", nameof(progressPercent));

        if (updatedById == Guid.Empty)
            throw new ArgumentException("Updated-by is required.", nameof(updatedById));

        return new GoalProgressUpdate
        {
            GoalId = goalId,
            ProgressPercent = progressPercent,
            Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim(),
            UpdatedById = updatedById,
            RecordedAt = recordedAt
        };
    }
}
