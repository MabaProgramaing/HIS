export type PurchaseRequisitionStatus =
  | 'Draft'
  | 'Submitted'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Rejected'
  | 'Returned'
  | 'Sourcing'
  | 'Closed'
  | 'Cancelled';

export type PurchaseRequisitionPriority = 'Routine' | 'Urgent' | 'Emergency';

export const REQUISITION_PRIORITIES: PurchaseRequisitionPriority[] = ['Routine', 'Urgent', 'Emergency'];

export type RequisitionLineUrgency = 'Routine' | 'Urgent' | 'Emergency';

export const REQUISITION_LINE_URGENCIES: RequisitionLineUrgency[] = ['Routine', 'Urgent', 'Emergency'];

export type RequisitionDecision = 'Approve' | 'Reject' | 'Return';

export interface PurchaseRequisitionLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  quantity: number;
  requestedUomId: string;
  estimatedUnitCost: number | null;
  requiredByDate: string | null;
  justification: string | null;
  urgency: RequisitionLineUrgency;
  specNotes: string | null;
  preferredSupplierId: string | null;
  costCenterRef: string | null;
  budgetRef: string | null;
  lineStatus: string;
  parentLineId: string | null;
}

export interface PurchaseRequisition {
  id: string;
  number: string;
  facilityId: string;
  departmentWarehouseId: string;
  requestorId: string;
  businessPurpose: string | null;
  priority: PurchaseRequisitionPriority;
  status: PurchaseRequisitionStatus;
  hasControlledItem: boolean;
  approvalNote: string | null;
  estimatedTotal: number;
  createdAt: string;
  submittedAt: string | null;
  decidedAt: string | null;
  lines: PurchaseRequisitionLine[];
}

export interface PurchaseRequisitionSummary {
  id: string;
  number: string;
  departmentWarehouseId: string;
  requestorId: string;
  priority: PurchaseRequisitionPriority;
  status: PurchaseRequisitionStatus;
  hasControlledItem: boolean;
  estimatedTotal: number;
  createdAt: string;
  submittedAt: string | null;
}

export interface CreateRequisitionLineInput {
  itemId: string;
  quantity: number;
  requestedUomId: string;
  estimatedUnitCost: number | null;
  requiredByDate: string | null;
  justification: string | null;
  urgency: RequisitionLineUrgency;
  specNotes: string | null;
  preferredSupplierId: string | null;
  costCenterRef: string | null;
  budgetRef: string | null;
}

export interface CreateRequisitionRequest {
  facilityId: string;
  departmentWarehouseId: string;
  businessPurpose: string | null;
  priority: PurchaseRequisitionPriority;
  lines: CreateRequisitionLineInput[];
}
