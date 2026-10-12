export type PatientChargeStatus = 'Open' | 'Invoiced' | 'Reversed';

/** One billable thing a patient was given, captured from a clinical module and waiting for a price and an invoice. */
export interface PatientCharge {
  id: string;
  sourceType: string;
  sourceId: string;
  patientId: string;
  encounterId: string;
  itemId: string;
  itemCode: string | null;
  itemName: string | null;
  originalQuantity: number;
  /** What is chargeable now: the original less anything withdrawn before invoicing. */
  quantity: number;
  /** Returned after invoicing -- the part of the invoice that needs a credit. */
  creditDueQuantity: number;
  /** Already credited on a customer credit note. */
  creditedQuantity: number;
  chargedAt: string;
  status: PatientChargeStatus;
  salesInvoiceId: string | null;
  salesInvoiceNumber: string | null;
  creditNoteId: string | null;
}

export interface PatientChargePolicy {
  defaultPriceListId: string | null;
  /** Applied to every invoiced line when invoicing names no tax code; null bills them untaxed. */
  defaultTaxCodeId: string | null;
}

export interface CreditReturnsRequest {
  salesInvoiceId: string;
  fiscalPeriodId: string;
  creditDate: string;
}

export interface InvoicePatientChargesRequest {
  fiscalPeriodId: string;
  invoiceDate: string;
  /** Null bills the patient's own account, created from their record on first use. */
  customerId: string | null;
  /** Null uses the default price list. */
  priceListId: string | null;
  encounterId: string | null;
  patientId: string | null;
}
