namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §42's shift marketplace actions, unified into one request entity distinguished by type.</summary>
public enum ShiftSwapType
{
    Swap = 1,
    Offer = 2,
    Pickup = 3
}
