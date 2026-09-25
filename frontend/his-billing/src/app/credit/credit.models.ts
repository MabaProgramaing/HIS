export type CreditLimitAction = 'Warn' | 'Block' | 'RequireApproval';

export type CreditDocumentType = 'SalesOrder' | 'SalesInvoice';

export type CreditLimitApprovalStatus = 'Pending' | 'Approved' | 'Rejected' | 'Overridden';

export const CREDIT_LIMIT_ACTION_OPTIONS: { value: CreditLimitAction; label: string }[] = [
  { value: 'Warn', label: 'Warn' },
  { value: 'Block', label: 'Block' },
  { value: 'RequireApproval', label: 'Require approval' },
];

/** A customer's credit position (spec §13). Overdue is part of outstanding, not added to it. */
export interface CreditExposure {
  customerId: string;
  customerCode: string;
  customerName: string;
  creditLimit: number;
  hasLimit: boolean;
  /** The customer's own breach action; null follows the system-wide policy. */
  customerAction: CreditLimitAction | null;
  effectiveAction: CreditLimitAction;
  outstandingInvoices: number;
  overdueAmount: number;
  openOrders: number;
  exposure: number;
  availableCredit: number | null;
  isOverLimit: boolean;
}

export interface CreditControlPolicy {
  limitAction: CreditLimitAction;
  isConfigured: boolean;
}

export interface CreditLimitApproval {
  id: string;
  documentType: CreditDocumentType;
  documentId: string;
  documentNumber: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  documentAmount: number;
  exposureAtRequest: number;
  creditLimitAtRequest: number;
  excessAmount: number;
  status: CreditLimitApprovalStatus;
  requestedAt: string;
  requestedBy: string | null;
  decidedAt: string | null;
  decisionReason: string | null;
}
