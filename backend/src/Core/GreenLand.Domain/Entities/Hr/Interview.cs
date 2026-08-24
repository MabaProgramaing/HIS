using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One scheduled interview round for a <see cref="JobApplication"/> (spec §14). Panel members and their scorecards are separate child entities so a panel interview can carry more than one scorer.</summary>
public sealed class Interview : AuditableEntity
{
    public Guid ApplicationId { get; private set; }

    public InterviewType InterviewType { get; private set; }

    public DateTimeOffset ScheduledAt { get; private set; }

    public int DurationMinutes { get; private set; }

    public string? Location { get; private set; }

    public string? VideoLink { get; private set; }

    public InterviewStatus Status { get; private set; }

    public string? Notes { get; private set; }

    private Interview()
    {
    }

    public static Interview Create(
        Guid applicationId, InterviewType interviewType, DateTimeOffset scheduledAt, int durationMinutes, string? location, string? videoLink, string? notes)
    {
        if (applicationId == Guid.Empty)
            throw new ArgumentException("Application is required.", nameof(applicationId));

        if (durationMinutes <= 0)
            throw new ArgumentException("Duration must be greater than 0.", nameof(durationMinutes));

        return new Interview
        {
            ApplicationId = applicationId,
            InterviewType = interviewType,
            ScheduledAt = scheduledAt,
            DurationMinutes = durationMinutes,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            VideoLink = string.IsNullOrWhiteSpace(videoLink) ? null : videoLink.Trim(),
            Status = InterviewStatus.Scheduled,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void Reschedule(DateTimeOffset newScheduledAt)
    {
        if (Status is not (InterviewStatus.Scheduled or InterviewStatus.Rescheduled))
            throw new InvalidOperationException("Only a scheduled interview can be rescheduled.");

        ScheduledAt = newScheduledAt;
        Status = InterviewStatus.Rescheduled;
    }

    public void Cancel()
    {
        if (Status is InterviewStatus.Completed or InterviewStatus.Cancelled)
            throw new InvalidOperationException("This interview is already closed out.");

        Status = InterviewStatus.Cancelled;
    }

    public void Complete()
    {
        if (Status is not (InterviewStatus.Scheduled or InterviewStatus.Rescheduled))
            throw new InvalidOperationException("Only a scheduled interview can be completed.");

        Status = InterviewStatus.Completed;
    }

    public void MarkNoShow()
    {
        if (Status is not (InterviewStatus.Scheduled or InterviewStatus.Rescheduled))
            throw new InvalidOperationException("Only a scheduled interview can be marked no-show.");

        Status = InterviewStatus.NoShow;
    }
}
