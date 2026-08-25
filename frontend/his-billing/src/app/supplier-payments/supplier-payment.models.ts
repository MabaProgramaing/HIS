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
  journalEntryId: string;
  status: 'Posted' | 'Cancelled';
  allocations: SupplierPaymentAllocation[];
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
}

export interface CancelSupplierPaymentRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
