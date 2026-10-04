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
  /** The bank/wire reference or cheque number this payment was recorded from, if any. The same one cannot be reused for this customer (spec §102). */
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
  paymentReference: string | null;
  /** The payment-date rate entered by hand; null takes the recorded rate. Only meaningful for foreign-currency invoices. */
  exchangeRate: number | null;
  /** The branch the payment was taken at; its journal lines carry it. */
  branchId?: string | null;
  /** Cash counted in the smallest coin in use: settle each invoice in full when within a coin of its balance. */
  applyCashRounding?: boolean;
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
  paymentReference: string | null;
  /** The group company the advance is held for; it can only settle that company's invoices. */
  companyId: string | null;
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
