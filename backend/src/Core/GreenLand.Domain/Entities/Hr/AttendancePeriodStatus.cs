namespace GreenLand.Domain.Entities.Hr;

/// <summary>Stored as a string, so member order/numeric value is display-only. Spec §13.5's exact
/// "Open, Review, Closed, Exported/Posted" period-closing lifecycle.</summary>
public enum AttendancePeriodStatus
{
    Open = 1,
    Review = 2,
    Closed = 3,
    Exported = 4
}
