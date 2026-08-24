namespace GreenLand.Domain.Entities.Hr;

/// <summary>Mirrors spec §80's Incident → Investigation → Hearing → Decision → Closure flow. The "Warning/Action" and "Appeal" steps live on the child <see cref="DisciplinaryAction"/> rows instead of as case-level states, since a case can carry more than one action.</summary>
public enum DisciplinaryCaseStatus
{
    Reported,
    UnderInvestigation,
    HearingScheduled,
    DecisionMade,
    Closed
}
