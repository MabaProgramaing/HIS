export type PurchaseInvoiceStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled' | 'Paid' | 'PartiallyPaid';

export interface PurchaseInvoice {
  id: string;
  number: string;
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  description: string | null;
  payableAccountId: string;
  expenseAccountId: string;
  amount: number;
  amountPaid: number;
  amountCredited: number;
  balance: number;
  status: PurchaseInvoiceStatus;
  journalEntryId: string | null;
  voidJournalEntryId: string | null;
}

export interface CreatePurchaseInvoiceRequest {
  supplierId: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  payableAccountId: string;
  expenseAccountId: string;
  amount: number;
  description: string | null;
}

export interface IssueSupplierDebitNoteRequest {
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export type SupplierDebitNoteStatus = 'Posted' | 'Cancelled';

export interface SupplierDebitNote {
  id: string;
  number: string;
  purchaseInvoiceId: string;
  supplierId: string;
  debitNoteDate: string;
  description: string | null;
  amount: number;
  status: SupplierDebitNoteStatus;
  journalEntryId: string;
}

export interface CancelSupplierDebitNoteRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
