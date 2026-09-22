export type SalesInvoiceStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled' | 'Paid' | 'PartiallyPaid';

export interface SalesInvoice {
  id: string;
  number: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  description: string | null;
  receivableAccountId: string;
  revenueAccountId: string;
  amount: number;
  amountPaid: number;
  amountCredited: number;
  balance: number;
  status: SalesInvoiceStatus;
  journalEntryId: string | null;
  voidJournalEntryId: string | null;
  salespersonId: string | null;
}

export interface CreateSalesInvoiceRequest {
  customerId: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  /** Left null, resolved from the "SalesInvoicePosted" posting rule (spec §83). */
  receivableAccountId: string | null;
  revenueAccountId: string | null;
  amount: number;
  description: string | null;
}

export interface IssueCustomerCreditNoteRequest {
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export type CustomerCreditNoteStatus = 'Posted' | 'Cancelled';

export interface CustomerCreditNote {
  id: string;
  number: string;
  salesInvoiceId: string;
  customerId: string;
  creditNoteDate: string;
  description: string | null;
  amount: number;
  status: CustomerCreditNoteStatus;
  journalEntryId: string;
}

export interface CancelCustomerCreditNoteRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
