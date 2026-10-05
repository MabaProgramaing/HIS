using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Where a workflow's source record lives in the web client, as an app-relative path the notification
/// bell can open (each module is its own SPA under its base href, e.g. <c>/hr/</c>). Keyed by the
/// <c>SourceModule</c>/<c>SourceEntityType</c> pair the integration handlers write.
/// <para>
/// Types whose module has a page for one record link to it; types whose module only lists them link to
/// that list. A type with no page at all gets no link rather than a guessed one. Mirrors
/// <c>his-workflow/src/app/shared/source-link.ts</c>, which renders the same link on the instance and
/// task pages -- change both together.
/// </para>
/// </summary>
public static class WorkflowSourceLinks
{
    private static readonly Dictionary<string, Func<string, string>> Routes = new(StringComparer.Ordinal)
    {
        ["hr/LeaveRequest"] = id => $"/hr/leave-requests/{id}",
        ["hr/AttendanceAdjustmentRequest"] = id => $"/hr/attendance-adjustments/{id}",
        ["hr/CompensationChangeRequest"] = id => $"/hr/compensation-requests/{id}",
        ["hr/ExpenseClaim"] = id => $"/hr/expense-claims/{id}",
        ["hr/PayrollRun"] = id => $"/hr/payroll-runs/{id}",
        ["hr/PrivilegeRequest"] = id => $"/hr/privileges/requests/{id}",
        ["hr/RecruitmentRequisition"] = id => $"/hr/requisitions/{id}",
        ["inventory/InventoryAdjustment"] = id => $"/inventory/adjustments/{id}",
        ["inventory/DisposalRequest"] = id => $"/inventory/disposals/{id}",
        ["inventory/PurchaseOrder"] = id => $"/inventory/purchase-orders/{id}",
        ["inventory/PurchaseRequisition"] = id => $"/inventory/requisitions/{id}",
        ["inventory/DepartmentRequisition"] = id => $"/inventory/department-requisitions/{id}",
        ["inventory/StockTransfer"] = id => $"/inventory/stock-transfers/{id}",
        ["inventory/QuarantineRelease"] = _ => "/inventory/quarantine",
        ["billing/Quotation"] = _ => "/billing/quotations",
        ["billing/SalesOrder"] = _ => "/billing/sales-orders",
        ["billing/SalesControlApproval"] = _ => "/billing/sales-controls",
        ["pharmacy/PharmacyAuthorizationRequest"] = _ => "/pharmacy/authorizations",
    };

    public static string? For(string sourceModule, string sourceEntityType, string sourceEntityId) =>
        Routes.TryGetValue($"{sourceModule}/{sourceEntityType}", out var route)
            ? route(Uri.EscapeDataString(sourceEntityId))
            : null;

    public static string? For(WorkflowInstance instance) =>
        For(instance.SourceModule, instance.SourceEntityType, instance.SourceEntityId);

    /// <summary>The workflow app's page for one task -- where the assignee acts on it.</summary>
    public static string ForTask(Guid taskId) => $"/workflow/tasks/{taskId}";
}
