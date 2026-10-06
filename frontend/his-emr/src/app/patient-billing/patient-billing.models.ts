export type ServiceCategory = 'Consultation' | 'Procedure' | 'Laboratory' | 'Imaging' | 'Nursing' | 'Room' | 'Other';
export type OrderableKind = 'LabTest' | 'ImagingStudy' | 'Procedure';
export type ChargeStatus = 'Pending' | 'Invoiced' | 'Voided';

export const SERVICE_CATEGORIES: ServiceCategory[] = ['Consultation', 'Procedure', 'Laboratory', 'Imaging', 'Nursing', 'Room', 'Other'];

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
  billableServiceId: string;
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
}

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
}

export interface PatientInvoiceResult {
  invoiceId: string;
  number: string;
  amount: number;
  posted: boolean;
  notPostedReason: string | null;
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
