namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Whether the business is currently willing to buy from, and pay, a supplier (spec §122 Approved
/// Suppliers / Supplier Blacklist). Separate from <see cref="Supplier.IsActive"/>, which retires a
/// supplier record entirely: an on-hold supplier is a live relationship with a temporary stop on it,
/// and a blacklisted one is a deliberate, recorded refusal.
/// </summary>
public enum SupplierProcurementStatus
{
    Approved = 1,
    OnHold = 2,
    Blacklisted = 3,
}
