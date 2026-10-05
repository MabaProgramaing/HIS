/**
 * Where a workflow's source record lives in its own module app. Each module is a separate SPA under
 * its base href on the same origin, so these are plain hrefs, not router links.
 *
 * `record` routes open the one record by its id (the instance's SourceEntityId). Types whose module has
 * no per-record page link to the list they appear in, and say so, rather than pretending to deep-link.
 * Keyed by `${SourceModule}/${SourceEntityType}` exactly as the integration handlers write them.
 * Mirrors backend `WorkflowSourceLinks`, which puts the same link on notifications -- change both together.
 */
const SOURCE_ROUTES: Record<string, { record?: (id: string) => string; list?: string }> = {
  'hr/LeaveRequest': { record: (id) => `/hr/leave-requests/${id}` },
  'hr/AttendanceAdjustmentRequest': { record: (id) => `/hr/attendance-adjustments/${id}` },
  'hr/CompensationChangeRequest': { record: (id) => `/hr/compensation-requests/${id}` },
  'hr/ExpenseClaim': { record: (id) => `/hr/expense-claims/${id}` },
  'hr/PayrollRun': { record: (id) => `/hr/payroll-runs/${id}` },
  'hr/PrivilegeRequest': { record: (id) => `/hr/privileges/requests/${id}` },
  'hr/RecruitmentRequisition': { record: (id) => `/hr/requisitions/${id}` },
  'inventory/InventoryAdjustment': { record: (id) => `/inventory/adjustments/${id}` },
  'inventory/DisposalRequest': { record: (id) => `/inventory/disposals/${id}` },
  'inventory/PurchaseOrder': { record: (id) => `/inventory/purchase-orders/${id}` },
  'inventory/PurchaseRequisition': { record: (id) => `/inventory/requisitions/${id}` },
  'inventory/DepartmentRequisition': { record: (id) => `/inventory/department-requisitions/${id}` },
  'inventory/StockTransfer': { record: (id) => `/inventory/stock-transfers/${id}` },
  'inventory/QuarantineRelease': { list: '/inventory/quarantine' },
  'billing/Quotation': { list: '/billing/quotations' },
  'billing/SalesOrder': { list: '/billing/sales-orders' },
  'billing/SalesControlApproval': { list: '/billing/sales-controls' },
  'pharmacy/PharmacyAuthorizationRequest': { list: '/pharmacy/authorizations' },
};

export interface SourceLink {
  href: string;
  /** False when the module only has a list page for this type. */
  isRecord: boolean;
}

export function sourceLink(module: string, entityType: string, entityId: string): SourceLink | null {
  const route = SOURCE_ROUTES[`${module}/${entityType}`];
  if (route?.record) return { href: route.record(encodeURIComponent(entityId)), isRecord: true };
  if (route?.list) return { href: route.list, isRecord: false };
  return null;
}

/** Entity types with a bilingual label under `sourceTypes.*`; anything else shows its raw name. */
export const KNOWN_SOURCE_TYPES = [
  'LeaveRequest', 'AttendanceAdjustmentRequest', 'CompensationChangeRequest', 'ExpenseClaim', 'PayrollRun',
  'PrivilegeRequest', 'RecruitmentRequisition', 'InventoryAdjustment', 'DisposalRequest', 'PurchaseOrder',
  'PurchaseRequisition', 'DepartmentRequisition', 'StockTransfer', 'QuarantineRelease', 'Quotation', 'SalesOrder',
  'SalesControlApproval', 'CreditLimitApproval', 'PharmacyAuthorizationRequest',
];
