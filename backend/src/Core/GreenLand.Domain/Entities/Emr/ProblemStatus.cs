namespace GreenLand.Domain.Entities.Emr;

/// <summary>Never used to delete a problem row — only to record its clinical state over time (spec §18).</summary>
public enum ProblemStatus
{
    Active = 1,
    Inactive = 2,
    Resolved = 3,
    Recurrence = 4,
    Remission = 5,
    Unknown = 6,
}
