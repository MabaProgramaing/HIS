namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Lifecycle of a request to compound something (spec §33, §34).</summary>
public enum CompoundingOrderStatus
{
    Requested = 1,
    InPreparation = 2,
    Completed = 3,
    Cancelled = 4,
}
