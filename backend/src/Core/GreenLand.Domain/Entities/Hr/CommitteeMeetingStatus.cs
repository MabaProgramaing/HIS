namespace GreenLand.Domain.Entities.Hr;

/// <summary>Lifecycle of a <see cref="CommitteeMeeting"/> (spec §207).</summary>
public enum CommitteeMeetingStatus
{
    Scheduled = 1,
    Held = 2,
    Cancelled = 3
}
