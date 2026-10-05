using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Append-only, materialized cross-context timeline row — the same architectural pattern the
/// codebase already uses for AuditEvent, applied to clinical history instead of security
/// history. Written only by domain-event handlers reacting to other EMR aggregates; never
/// created directly by a user command (see PHASE_1_BLUEPRINT.md §2). Not soft-deletable in the
/// normal sense: a later correction appends a new event rather than mutating this one
/// (spec §81 — history is never silently rewritten).
/// </summary>
public sealed class ClinicalTimelineEvent : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public string EventType { get; private set; } = null!;

    public DateTimeOffset EventTime { get; private set; }

    /// <summary>English summary: the fallback for clients and the text audit and search read.</summary>
    public string Summary { get; private set; } = null!;

    /// <summary>Message key the client renders as <c>emr.timeline.&lt;key&gt;</c>; null on entries written before keys existed.</summary>
    public string? SummaryKey { get; private set; }

    /// <summary>The key's parameters as <c>{"text":{...},"enum":{...}}</c> JSON (see <see cref="TimelineSummary"/>).</summary>
    public string? SummaryParams { get; private set; }

    public string SourceEntityType { get; private set; } = null!;

    public Guid SourceEntityId { get; private set; }

    public Guid? ProviderId { get; private set; }

    public string? Facility { get; private set; }

    public string? Department { get; private set; }

    private ClinicalTimelineEvent()
    {
    }

    public static ClinicalTimelineEvent Create(
        Guid patientId,
        string eventType,
        DateTimeOffset eventTime,
        string summary,
        string sourceEntityType,
        Guid sourceEntityId,
        Guid? encounterId = null,
        Guid? providerId = null,
        string? facility = null,
        string? department = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("Summary is required.", nameof(summary));

        if (string.IsNullOrWhiteSpace(sourceEntityType))
            throw new ArgumentException("Source entity type is required.", nameof(sourceEntityType));

        return new ClinicalTimelineEvent
        {
            PatientId = patientId,
            EncounterId = encounterId,
            EventType = eventType.Trim(),
            EventTime = eventTime,
            Summary = summary.Trim(),
            SourceEntityType = sourceEntityType.Trim(),
            SourceEntityId = sourceEntityId,
            ProviderId = providerId,
            Facility = string.IsNullOrWhiteSpace(facility) ? null : facility.Trim(),
            Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
        };
    }

    /// <summary>A timeline entry the client can render in the reader's language (see <see cref="TimelineSummary"/>).</summary>
    public static ClinicalTimelineEvent Create(
        Guid patientId,
        string eventType,
        DateTimeOffset eventTime,
        TimelineSummary summary,
        string sourceEntityType,
        Guid sourceEntityId,
        Guid? encounterId = null,
        Guid? providerId = null,
        string? facility = null,
        string? department = null)
    {
        ArgumentNullException.ThrowIfNull(summary);

        var timelineEvent = Create(
            patientId, eventType, eventTime, summary.English, sourceEntityType, sourceEntityId,
            encounterId, providerId, facility, department);
        timelineEvent.SummaryKey = string.IsNullOrWhiteSpace(summary.Key) ? null : summary.Key.Trim();
        timelineEvent.SummaryParams = summary.ParamsJson();
        return timelineEvent;
    }
}
