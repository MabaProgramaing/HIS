export type ServiceCategory = 'Consultation' | 'Procedure' | 'Laboratory' | 'Imaging' | 'Nursing' | 'Room' | 'Other' | 'Pharmacy';
export type OrderableKind = 'LabTest' | 'ImagingStudy' | 'Procedure';
export type ChargeStatus = 'Pending' | 'Invoiced' | 'Voided';

export const SERVICE_CATEGORIES: ServiceCategory[] = ['Consultation', 'Procedure', 'Laboratory', 'Imaging', 'Nursing', 'Room', 'Other'];

/** What a plan can cover: every service category, plus medication dispensed by the pharmacy (never a priced service). */
export const COVERAGE_CATEGORIES: ServiceCategory[] = [...SERVICE_CATEGORIES, 'Pharmacy'];

export interface BillableService {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  category: ServiceCategory;
  price: number;
  departmentItemId: string | null;
  department: string | null;
  revenueAccountId: string | null;
  isActive: boolean;
  orderableKind: OrderableKind | null;
  orderableDefinitionId: string | null;
  orderable: string | null;
}

export interface PatientCharge {
  id: string;
  /** Null for medication dispensed by the pharmacy, which is charged from the dispensed item. */
  billableServiceId: string | null;
  inventoryItemId: string | null;
  /** False while dispensed medication waits for the patient price list to price it. */
  isPriced: boolean;
  creditDueQuantity: number;
  creditedQuantity: number;
  serviceCode: string;
  description: string;
  descriptionAr: string | null;
  category: ServiceCategory;
  quantity: number;
  unitPrice: number;
  amount: number;
  status: ChargeStatus;
  encounterId: string | null;
  appointmentId: string | null;
  chargedAt: string;
  salesInvoiceId: string | null;
  invoiceNumber: string | null;
  voidReason: string | null;
  automatic: boolean;
  clinicalOrderId: string | null;
  insurerShare: number;
  patientShare: number;
  copayAmount: number;
  approvalNumber: string | null;
  needsApproval: boolean;
  claimStatus: ClaimLineStatus | null;
  claimRejectedAmount: number;
  claimRejectionReason: string | null;
}

/** Where a charge's insurer share stands. */
export type ClaimLineStatus = 'Unclaimed' | 'InClaim' | 'Claimed' | 'Accepted' | 'PartlyRejected' | 'Rejected';

export interface PatientInvoice {
  id: string;
  number: string;
  invoiceDate: string;
  status: string;
  amount: number;
  amountPaid: number;
  balance: number;
  currencyCode: string | null;
}

export interface CashAccount {
  id: string;
  code: string;
  name: string;
}

export interface PatientBilling {
  patientId: string;
  customerId: string | null;
  charges: PatientCharge[];
  invoices: PatientInvoice[];
  pendingAmount: number;
  outstandingBalance: number;
  hasOpenFiscalPeriod: boolean;
  cashAccounts: CashAccount[];
  insurance: PatientInsurance | null;
  pendingInsurerAmount: number;
}

/** The patient's invoice for their share (null when the payer covers everything) and the insurer shares left to claim. */
export interface PatientInvoiceResult {
  invoiceId: string | null;
  number: string | null;
  amount: number;
  posted: boolean;
  notPostedReason: string | null;
  insurerAmount: number;
}

// --- insurance ------------------------------------------------------------------------------------

export type PayerKind = 'Government' | 'Private' | 'Unrwa' | 'Charity';

export const PAYER_KINDS: PayerKind[] = ['Government', 'Private', 'Unrwa', 'Charity'];

export interface Coverage {
  category: ServiceCategory;
  coveragePercent: number;
  requiresApproval: boolean;
}

export interface PayerPlan {
  id: string;
  payerId: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  visitCopay: number;
  annualCap: number | null;
  isActive: boolean;
  coverage: Coverage[];
}

export interface InsurancePayer {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  kind: PayerKind;
  customerId: string;
  isActive: boolean;
  plans: PayerPlan[];
}

export interface PatientInsurance {
  id: string;
  planId: string;
  planCode: string;
  plan: string;
  planAr: string | null;
  payerId: string;
  payerCode: string;
  payer: string;
  payerAr: string | null;
  payerKind: PayerKind;
  memberNumber: string;
  validFrom: string;
  validTo: string | null;
  inForce: boolean;
  visitCopay: number;
  annualCap: number | null;
  usedThisYear: number;
  coverage: Coverage[];
}

export interface PayerPlanRequest {
  nameEn: string;
  nameAr: string | null;
  visitCopay: number;
  annualCap: number | null;
  coverage: Coverage[];
}

export type ClaimBatchStatus = 'Draft' | 'Submitted' | 'Settled';

export interface UnclaimedShares {
  payerId: string;
  payerCode: string;
  payer: string;
  payerAr: string | null;
  payerKind: PayerKind;
  chargeCount: number;
  amount: number;
  oldestServiceDate: string | null;
  newestServiceDate: string | null;
}

export interface ClaimBatch {
  id: string;
  number: string;
  payerId: string;
  payerCode: string;
  payer: string;
  payerAr: string | null;
  periodFrom: string;
  periodTo: string;
  status: ClaimBatchStatus;
  lineCount: number;
  claimedAmount: number;
  rejectedAmount: number;
  salesInvoiceId: string | null;
  invoiceNumber: string | null;
  invoiceStatus: string | null;
  amountPaid: number;
  balance: number;
  submittedAt: string | null;
  settledAt: string | null;
}

export interface ClaimLine {
  chargeId: string;
  patientId: string;
  mrn: string;
  patientName: string;
  memberNumber: string | null;
  serviceDate: string;
  serviceCode: string;
  description: string;
  descriptionAr: string | null;
  category: ServiceCategory;
  amount: number;
  insurerShare: number;
  approvalNumber: string | null;
  rejectedAmount: number;
  rejectionReason: string | null;
}

export interface ClaimBatchDetail {
  batch: ClaimBatch;
  lines: ClaimLine[];
  hasOpenFiscalPeriod: boolean;
  cashAccounts: CashAccount[];
}

export interface ClaimSubmitResult {
  invoiceId: string;
  number: string;
  amount: number;
  posted: boolean;
  notPostedReason: string | null;
}

export interface ClaimRejection {
  chargeId: string;
  amount: number;
  reasonItemId: string;
}

export function payerKindKey(kind: PayerKind): string {
  return `emr.ins.kind${kind}`;
}

export interface BillableServiceRequest {
  nameEn: string;
  nameAr: string | null;
  category: ServiceCategory;
  price: number;
  departmentItemId: string | null;
  revenueAccountId: string | null;
  orderableKind: OrderableKind | null;
  orderableDefinitionId: string | null;
}

/** The base currency (ILS) unless the invoice says otherwise. */
export function money(amount: number, currency?: string | null): string {
  return new Intl.NumberFormat('en-US', { style: 'currency', currency: currency || 'ILS', minimumFractionDigits: 2 }).format(amount);
}

export function categoryKey(category: ServiceCategory): string {
  return `emr.s.serviceCategory${category}`;
}

/** The orderable each category can be charged for automatically, and where to look it up. */
export const ORDERABLE_FOR: Partial<Record<ServiceCategory, { kind: OrderableKind; source: 'lab-tests' | 'radiology-studies' | 'procedures' }>> = {
  Laboratory: { kind: 'LabTest', source: 'lab-tests' },
  Imaging: { kind: 'ImagingStudy', source: 'radiology-studies' },
  Procedure: { kind: 'Procedure', source: 'procedures' },
};
