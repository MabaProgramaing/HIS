namespace GreenLand.Domain.Entities.Hr;

/// <summary>The fixed readiness scale spec §75 lists.</summary>
public enum SuccessionReadinessLevel
{
    ReadyNow,
    ReadyIn6Months,
    ReadyIn1Year,
    ReadyIn2Years,
    DevelopmentRequired
}
