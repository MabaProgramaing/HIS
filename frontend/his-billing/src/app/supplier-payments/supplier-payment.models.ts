export interface SupplierPaymentAllocation {
  purchaseInvoiceId: string;
  purchaseInvoiceNumber: string;
  amount: number;
}

export interface SupplierPayment {
  id: string;
  number: string;
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  fiscalPeriodId: string;
  paymentDate: string;
  description: string | null;
  cashAccountId: string;
  amount: number;
  unappliedAmount: number;
  remainingCredit: number;
  journalEntryId: string;
  status: 'Posted' | 'Cancelled';
  allocations: SupplierPaymentAllocation[];
  /** The bank/wire reference or cheque number this payment was recorded from, if any. The same one cannot be reused for this supplier (spec §102). */
  paymentReference: string | null;
  /** The currency the payment moved in -- its invoices' currency (spec §44); null means the base currency. */
  currencyCode: string | null;
  /** The rate on the payment date the cash was converted at. */
  exchangeRate: number;
  /** Realized exchange gain (positive) or loss (negative) in the base currency (spec §46). */
  realizedExchangeDifference: number;
  /** The group company that received/made the payment; null in a single-company setup. */
  companyId: string | null;
}

export interface SupplierPaymentAllocationInput {
  purchaseInvoiceId: string;
  amount: number;
}

export interface RecordSupplierPaymentRequest {
  supplierId: string;
  fiscalPeriodId: string;
  paymentDate: string;
  cashAccountId: string;
  description: string | null;
  allocations: SupplierPaymentAllocationInput[];
  paymentReference: string | null;
  /** The payment-date rate entered by hand; null takes the recorded rate. Only meaningful for foreign-currency invoices. */
  exchangeRate: number | null;
  /** The branch the payment was taken at; its journal lines carry it. */
  branchId?: string | null;
}

export interface CancelSupplierPaymentRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export interface RecordSupplierAdvanceRequest {
  supplierId: string;
  fiscalPeriodId: string;
  paymentDate: string;
  cashAccountId: string;
  advanceAccountId: string;
  amount: number;
  description: string | null;
  paymentReference: string | null;
  /** The group company the advance is held for; it can only settle that company's invoices. */
  companyId: string | null;
}

export interface ApplySupplierCreditRequest {
  purchaseInvoiceId: string;
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export interface RefundSupplierCreditRequest {
  amount: number;
  cashAccountId: string;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
