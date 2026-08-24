namespace GreenLand.Domain.Entities.Hr;

/// <summary>How a <see cref="LeavePolicy"/> credits days onto a <see cref="LeaveBalance"/> (spec §47).</summary>
public enum AccrualFrequency
{
    Monthly = 1,
    Annual = 2,
    Upfront = 3
}
