namespace GreenLand.Application.Features.Workflow.Integration.InventoryAdjustment;

/// <summary>
/// The inventory-adjustment approval contract (spec §24, §37): stable codes both the Inventory
/// module and the shared workflow platform agree on.
/// </summary>
public static class InventoryAdjustmentWorkflowCodes
{
    public const string DefinitionCode = "inventory-adjustment-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "InventoryAdjustment";
    public const string ProcessCode = "INVENTORY_ADJUSTMENT_APPROVAL";
}
