export interface CustomerPayment {
  id: string;
  number: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  salesInvoiceId: string;
  salesInvoiceNumber: string;
  paymentDate: string;
  description: string | null;
  cashAccountId: string;
  amount: number;
  journalEntryId: string;
}

export interface RecordCustomerPaymentRequest {
  salesInvoiceId: string;
  amount: number;
  paymentDate: string;
  cashAccountId: string;
  description: string | null;
}
