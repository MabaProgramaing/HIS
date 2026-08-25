export interface SupplierPayment {
  id: string;
  number: string;
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  purchaseInvoiceId: string;
  purchaseInvoiceNumber: string;
  paymentDate: string;
  description: string | null;
  cashAccountId: string;
  amount: number;
  journalEntryId: string;
}

export interface RecordSupplierPaymentRequest {
  purchaseInvoiceId: string;
  amount: number;
  paymentDate: string;
  cashAccountId: string;
  description: string | null;
}
