namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §36's supported shift patterns.</summary>
public enum ShiftType
{
    Morning = 1,
    Evening = 2,
    Night = 3,
    EightHour = 4,
    TenHour = 5,
    TwelveHour = 6,
    TwentyFourHour = 7,
    Flexible = 8,
    Split = 9,
    Custom = 10
}
