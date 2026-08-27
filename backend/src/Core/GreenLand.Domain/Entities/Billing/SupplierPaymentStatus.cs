namespace GreenLand.Domain.Entities.Billing;

/// <summary>Mirrors <see cref="CustomerPaymentStatus"/> for the AP side.</summary>
public enum SupplierPaymentStatus
{
    Posted = 1,
    Cancelled = 2
}
