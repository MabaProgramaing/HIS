namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §41's full roster lifecycle.</summary>
public enum RosterPeriodStatus
{
    Draft = 1,
    Review = 2,
    Approval = 3,
    Published = 4,
    Modified = 5,
    Locked = 6,
    Closed = 7
}
