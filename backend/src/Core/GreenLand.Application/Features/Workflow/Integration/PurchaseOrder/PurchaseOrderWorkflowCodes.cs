namespace GreenLand.Application.Features.Workflow.Integration.PurchaseOrder;

/// <summary>
/// The purchase-order approval contract (spec §6.5, §37): stable codes both the Inventory module and
/// the shared workflow platform agree on. Approval is optional by policy — leaving the definition
/// unpublished lets orders be approved inline.
/// </summary>
public static class PurchaseOrderWorkflowCodes
{
    public const string DefinitionCode = "inventory-purchase-order-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "PurchaseOrder";
    public const string ProcessCode = "INVENTORY_PURCHASE_ORDER_APPROVAL";
}
