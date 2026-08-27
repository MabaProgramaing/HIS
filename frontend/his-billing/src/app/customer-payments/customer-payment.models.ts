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
  fiscalPeriodId: string;
  paymentDate: string;
  description: string | null;
  cashAccountId: string;
  amount: number;
  unappliedAmount: number;
  remainingCredit: number;
  journalEntryId: string;
  status: 'Posted' | 'Cancelled';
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

export interface CancelCustomerPaymentRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export interface RecordCustomerAdvanceRequest {
  customerId: string;
  fiscalPeriodId: string;
  paymentDate: string;
  cashAccountId: string;
  advanceAccountId: string;
  amount: number;
  description: string | null;
}

export interface ApplyCustomerCreditRequest {
  salesInvoiceId: string;
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export interface RefundCustomerCreditRequest {
  amount: number;
  cashAccountId: string;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
