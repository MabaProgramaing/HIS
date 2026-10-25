export type PatientChargeStatus = 'Pending' | 'Invoiced' | 'Voided';

/** One charge in the billing office's cross-patient worklist; medication comes from pharmacy dispenses. */
export interface PatientChargeListItem {
  id: string;
  patientId: string;
  mrn: string | null;
  patientName: string | null;
  code: string | null;
  description: string;
  category: string;
  originalQuantity: number;
  /** What is chargeable now: the original less anything returned before invoicing. */
  quantity: number;
  unitPrice: number;
  amount: number;
  /** False while a dispensed medication waits for the patient price list to price it. */
  isPriced: boolean;
  status: PatientChargeStatus;
  encounterId: string | null;
  chargedAt: string;
  salesInvoiceId: string | null;
  invoiceNumber: string | null;
  /** Returned after invoicing and not yet credited. */
  creditDueQuantity: number;
  creditedQuantity: number;
  creditNoteId: string | null;
  automatic: boolean;
}

export interface PatientChargePolicy {
  defaultPriceListId: string | null;
  /** The tax code on medication invoice lines; null bills them untaxed. */
  defaultTaxCodeId: string | null;
}

export interface PatientChargeFilter {
  status: PatientChargeStatus | null;
  category: string | null;
  creditDueOnly: boolean;
}
