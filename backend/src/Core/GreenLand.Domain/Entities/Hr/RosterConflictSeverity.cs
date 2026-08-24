namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §40's conflict severity scale.</summary>
public enum RosterConflictSeverity
{
    Information = 1,
    Warning = 2,
    Critical = 3,
    Blocking = 4
}
