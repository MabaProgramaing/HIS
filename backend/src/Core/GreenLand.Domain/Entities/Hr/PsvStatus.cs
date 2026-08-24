namespace GreenLand.Domain.Entities.Hr;

/// <summary>Primary Source Verification workflow status (spec §23): Requested → In Progress → Verified/Failed.</summary>
public enum PsvStatus
{
    Requested = 1,
    InProgress = 2,
    Verified = 3,
    Failed = 4
}
