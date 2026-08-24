using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Append-only ledger of every stage move a <see cref="JobApplication"/> goes through -- the timestamps this carries are what Recruitment Analytics (spec §15: Time to Fill, Time to Hire, conversion rates) is computed from.</summary>
public sealed class ApplicationStageHistory : AuditableEntity
{
    public Guid ApplicationId { get; private set; }

    public ApplicationStage? FromStage { get; private set; }

    public ApplicationStage ToStage { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public string? ChangedBy { get; private set; }

    public string? Notes { get; private set; }

    private ApplicationStageHistory()
    {
    }

    public static ApplicationStageHistory Create(
        Guid applicationId, ApplicationStage? fromStage, ApplicationStage toStage, DateTimeOffset changedAt, string? changedBy, string? notes)
    {
        if (applicationId == Guid.Empty)
            throw new ArgumentException("Application is required.", nameof(applicationId));

        return new ApplicationStageHistory
        {
            ApplicationId = applicationId,
            FromStage = fromStage,
            ToStage = toStage,
            ChangedAt = changedAt,
            ChangedBy = string.IsNullOrWhiteSpace(changedBy) ? null : changedBy.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }
}
