import { InvoiceLineDiscount } from '../discounts/discount.models';
import { InvoiceDiscountRequest, InvoiceDiscountType, InvoiceLineRequest } from '../shared/invoice-lines-editor.component';

export type SalesInvoiceStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled' | 'Paid' | 'PartiallyPaid';

export interface SalesInvoiceLine {
  id: string;
  lineNumber: number;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  description: string | null;
  quantity: number;
  unitPrice: number;
  discountType: InvoiceDiscountType | null;
  discountValue: number;
  discountAmount: number;
  netAmount: number;
  revenueAccountId: string;
  taxCodeId: string | null;
  taxGroupId: string | null;
  taxAmount: number;
  lineTotal: number;
  /** Where the line's discount came from, stage by stage (spec §43). */
  discount: InvoiceLineDiscount;
}

export interface SalesInvoiceLineRequest extends InvoiceLineRequest {
  /** Null uses the invoice's own revenue account. */
  revenueAccountId: string | null;
}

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
  taxAccountId: string | null;
  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  /** The grand total: subtotal - discountTotal + taxTotal. */
  amount: number;
  amountPaid: number;
  amountCredited: number;
  balance: number;
  status: SalesInvoiceStatus;
  journalEntryId: string | null;
  voidJournalEntryId: string | null;
  salespersonId: string | null;
  lines: SalesInvoiceLine[];
  contractId: string | null;
  /** A discount rule set picked for the whole invoice; or headerDiscountType for a manual one. */
  discountRuleSetId: string | null;
  discountRuleSetCode: string | null;
  headerDiscountType: InvoiceDiscountType | null;
  headerDiscountValue: number;
}

export interface CreateSalesInvoiceRequest extends InvoiceDiscountRequest {
  customerId: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  /** Left null, resolved from the "SalesInvoicePosted" posting rule (spec §83). */
  receivableAccountId: string | null;
  revenueAccountId: string | null;
  /** Output tax account; left null, resolved from the posting rule. Only needed when a line is taxed. */
  taxAccountId: string | null;
  description: string | null;
  lines: SalesInvoiceLineRequest[];
  /** The contract the invoice is raised under; makes that contract's discounts apply. */
  contractId: string | null;
}

export interface IssueCustomerCreditNoteRequest {
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export type CustomerCreditNoteStatus = 'Posted' | 'Cancelled';

export interface CustomerCreditNote {
  id: string;
  number: string;
  salesInvoiceId: string;
  customerId: string;
  creditNoteDate: string;
  description: string | null;
  amount: number;
  status: CustomerCreditNoteStatus;
  journalEntryId: string;
  /** The part of the amount that reverses output tax. */
  taxAmount: number;
}

export interface CancelCustomerCreditNoteRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
