using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Which group company's books a warehouse's stock belongs to (spec §47). Inventory owns the warehouse and knows nothing
/// of companies, so the link is Billing's: the inventory-to-ledger bridge tags every receipt, issue and adjustment posted
/// for the warehouse with this company, and sales documents shipping from it must belong to the same one.
/// </summary>
public sealed class WarehouseCompany : AuditableEntity
{
    public Guid WarehouseId { get; private set; }

    public Guid CompanyId { get; private set; }

    private WarehouseCompany()
    {
    }

    public static WarehouseCompany Create(Guid warehouseId, Guid companyId)
    {
        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var link = new WarehouseCompany { WarehouseId = warehouseId };
        link.Reassign(companyId);
        return link;
    }

    public void Reassign(Guid companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company is required.", nameof(companyId));

        CompanyId = companyId;
    }
}
