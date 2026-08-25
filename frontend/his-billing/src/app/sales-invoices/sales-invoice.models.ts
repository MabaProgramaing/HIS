export type SalesInvoiceStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled' | 'Paid';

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
  status: SalesInvoiceStatus;
  journalEntryId: string | null;
  voidJournalEntryId: string | null;
}

export interface CreateSalesInvoiceRequest {
  customerId: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  receivableAccountId: string;
  revenueAccountId: string;
  amount: number;
  description: string | null;
}
