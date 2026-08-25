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
