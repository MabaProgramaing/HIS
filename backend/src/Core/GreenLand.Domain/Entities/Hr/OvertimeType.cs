namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §45's overtime categories.</summary>
public enum OvertimeType
{
    Planned = 1,
    Unplanned = 2,
    Emergency = 3,
    Roster = 4,
    Holiday = 5,
    Night = 6
}
