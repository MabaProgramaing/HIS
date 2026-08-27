namespace GreenLand.Domain.Entities.Emr;

/// <summary>Forward-moving lifecycle (spec §34); Cancelled/Discontinued require a reason and are terminal.</summary>
public enum OrderStatus
{
    Draft = 1,
    Placed = 2,
    Accepted = 3,
    Scheduled = 4,
    InProgress = 5,
    Completed = 6,
    Resulted = 7,
    Cancelled = 8,
    Discontinued = 9,
}
