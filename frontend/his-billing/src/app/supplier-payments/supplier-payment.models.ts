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
  paymentDate: string;
  description: string | null;
  cashAccountId: string;
  amount: number;
  journalEntryId: string;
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
