namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Lifecycle of a shift or daily controlled-drug count (spec §22).</summary>
public enum ControlledReconciliationStatus
{
    Draft = 1,
    Balanced = 2,
    Discrepant = 3,
    Closed = 4,
}
