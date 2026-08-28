namespace GreenLand.Application.Features.Workflow.Integration.StockTransfer;

/// <summary>
/// The inter-warehouse transfer approval contract (spec §15, §37). Approval is optional by policy:
/// most routine transfers between a main store and its own departments need none, while transfers
/// that cross facilities or move controlled stock typically do.
/// </summary>
public static class StockTransferWorkflowCodes
{
    public const string DefinitionCode = "inventory-stock-transfer-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "StockTransfer";
    public const string ProcessCode = "INVENTORY_STOCK_TRANSFER_APPROVAL";
}
