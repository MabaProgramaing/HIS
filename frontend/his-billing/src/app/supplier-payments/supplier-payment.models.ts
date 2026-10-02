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
