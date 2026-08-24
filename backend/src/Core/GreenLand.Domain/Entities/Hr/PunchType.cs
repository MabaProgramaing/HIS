namespace GreenLand.Domain.Entities.Hr;

/// <summary>The kind of event a raw attendance punch records (spec §33).</summary>
public enum PunchType
{
    CheckIn = 1,
    CheckOut = 2,
    BreakStart = 3,
    BreakEnd = 4
}
