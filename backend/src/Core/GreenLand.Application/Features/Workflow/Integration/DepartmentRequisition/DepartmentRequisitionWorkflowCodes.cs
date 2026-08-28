namespace GreenLand.Application.Features.Workflow.Integration.DepartmentRequisition;

/// <summary>
/// The department-requisition approval contract (spec §14.2, §37): stable codes the Inventory module
/// and the shared workflow platform agree on. Approval is optional by policy — a site that lets ward
/// requests flow straight through simply publishes no definition under this code, and the requisition
/// is approved inline instead.
/// </summary>
public static class DepartmentRequisitionWorkflowCodes
{
    public const string DefinitionCode = "inventory-department-requisition-approval";
    public const string SourceModule = "inventory";
    public const string EntityType = "DepartmentRequisition";
    public const string ProcessCode = "INVENTORY_DEPARTMENT_REQUISITION_APPROVAL";
}
