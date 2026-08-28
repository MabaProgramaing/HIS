namespace GreenLand.Application.Features.Workflow.Integration.QuarantineRelease;

/// <summary>
/// The quarantine-release approval contract (spec §21, §37): stable codes the Inventory module and
/// the shared workflow platform agree on.
///
/// Unlike the requisition, adjustment and purchase-order seams, quarantine release has no persisted
/// request document to transition — the release is a ledger movement, so there is nothing to leave
/// sitting in a PendingExternalApproval state. Until a release-request document exists, the codes
/// stand alone as the reserved contract and the release itself is gated by the
/// <c>inventory:quarantine:release</c> permission. Introducing the approval flow means adding that
/// document plus start/outcome handlers alongside these codes; the codes are fixed now so the
/// platform side can be configured against them without a later rename.
/// </summary>
public static class QuarantineReleaseWorkflowCodes
{
    public const string DefinitionCode = "inventory-quarantine-release-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "QuarantineRelease";
    public const string ProcessCode = "INVENTORY_QUARANTINE_RELEASE_APPROVAL";
}
