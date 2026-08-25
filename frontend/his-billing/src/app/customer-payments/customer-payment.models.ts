export interface CustomerPaymentAllocation {
  salesInvoiceId: string;
  salesInvoiceNumber: string;
  amount: number;
}

export interface CustomerPayment {
  id: string;
  number: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  paymentDate: string;
  description: string | null;
  cashAccountId: string;
  amount: number;
  journalEntryId: string;
  allocations: CustomerPaymentAllocation[];
}

export interface CustomerPaymentAllocationInput {
  salesInvoiceId: string;
  amount: number;
}

export interface RecordCustomerPaymentRequest {
  customerId: string;
  fiscalPeriodId: string;
  paymentDate: string;
  cashAccountId: string;
  description: string | null;
  allocations: CustomerPaymentAllocationInput[];
}
