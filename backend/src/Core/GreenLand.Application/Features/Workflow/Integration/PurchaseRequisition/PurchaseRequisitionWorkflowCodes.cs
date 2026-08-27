namespace GreenLand.Application.Features.Workflow.Integration.PurchaseRequisition;

/// <summary>
/// The purchase-requisition approval contract (spec §6.1, §6.2, §37): stable codes both the
/// Inventory module and the shared workflow platform agree on.
/// </summary>
public static class PurchaseRequisitionWorkflowCodes
{
    public const string DefinitionCode = "inventory-purchase-requisition-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "PurchaseRequisition";
    public const string ProcessCode = "INVENTORY_PURCHASE_REQUISITION_APPROVAL";
}
