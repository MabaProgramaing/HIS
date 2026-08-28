namespace GreenLand.Application.Features.Workflow.Integration.DisposalRequest;

/// <summary>
/// The disposal approval contract (spec §21.2, §37): stable codes the Inventory module and the
/// shared workflow platform agree on. The entity type was already reserved in the platform's starter
/// catalog; this fills in the definition and process codes behind it.
/// </summary>
public static class DisposalRequestWorkflowCodes
{
    public const string DefinitionCode = "inventory-disposal-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "DisposalRequest";
    public const string ProcessCode = "INVENTORY_DISPOSAL_APPROVAL";
}
