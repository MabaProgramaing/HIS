namespace GreenLand.Domain.Entities.Emr;

/// <summary>Never used to delete a finding row — only to record its clinical state over time (spec §15).</summary>
public enum FindingClinicalStatus
{
    Active = 1,
    Improving = 2,
    Worsening = 3,
    Resolved = 4,
    Chronic = 5,
    Unknown = 6,
}
