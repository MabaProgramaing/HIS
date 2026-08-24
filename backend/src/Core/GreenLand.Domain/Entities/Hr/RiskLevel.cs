namespace GreenLand.Domain.Entities.Hr;

/// <summary>Shared fixed Low/Medium/High rating -- used for both <see cref="SuccessionPlan.RiskOfVacancy"/>
/// (spec §75) and <see cref="SuccessionCandidate.RetentionRisk"/> (spec §76's "Retention Risk"), the same
/// scale describing two different risks rather than two near-identical enums.</summary>
public enum RiskLevel
{
    Low,
    Medium,
    High
}
