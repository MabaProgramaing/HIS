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
  /** The transaction currency every amount above is in (spec §44); null means the base currency. */
  currencyCode: string | null;
  /** Base-currency units per unit of currencyCode, fixed when the invoice was drafted. */
  exchangeRate: number;
  exchangeRateDate: string | null;
  exchangeRateSource: 'Manual' | 'Api' | null;
  /** What the invoice was booked at in the base currency; null until it posts. */
  baseAmount: number | null;
  /** The open balance at the invoice's own rate, in the base currency; null until it posts. */
  baseBalance: number | null;
  /** The group company whose books the invoice belongs to; null in a single-company setup. */
  companyId: string | null;
  branchId?: string | null;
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
  /** Null uses the party's currency, else the base currency. */
  currencyCode: string | null;
  /** A rate entered by hand; null takes the recorded rate effective on the invoice date. */
  exchangeRate: number | null;
  /** The group company whose books the invoice belongs to; null in a single-company setup. */
  companyId: string | null;
  /** The branch the invoice is raised at; its journal lines carry it. */
  branchId?: string | null;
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
