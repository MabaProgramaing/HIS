import { InvoiceLineDiscount } from '../discounts/discount.models';
import { InvoiceDiscountRequest, InvoiceDiscountType, InvoiceLineRequest } from '../shared/invoice-lines-editor.component';

export type PurchaseInvoiceStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled' | 'Paid' | 'PartiallyPaid';

export interface PurchaseInvoiceLine {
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
  /** The GRNI account once the invoice is linked to a goods receipt. */
  expenseAccountId: string;
  taxCodeId: string | null;
  taxGroupId: string | null;
  taxAmount: number;
  lineTotal: number;
  /** Where the line's discount came from, stage by stage (spec §43). */
  discount: InvoiceLineDiscount;
}

export interface PurchaseInvoiceLineRequest extends InvoiceLineRequest {
  /** Null uses the invoice's own expense account. */
  expenseAccountId: string | null;
}

export interface PurchaseInvoice {
  id: string;
  number: string;
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  description: string | null;
  payableAccountId: string;
  expenseAccountId: string;
  purchaseInvoiceReferenceId: string | null;
  /** The posted landed cost whose third-party charges this invoice bills; its lines then clear that accrual. */
  landedCostAllocationId?: string | null;
  matchOutcome: PurchaseMatchOutcome;
  matchDetail: string | null;
  matchOverrideReason: string | null;
  matchOverriddenBy: string | null;
  taxAccountId: string | null;
  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  /** The grand total: subtotal - discountTotal + taxTotal. */
  amount: number;
  amountPaid: number;
  amountCredited: number;
  balance: number;
  status: PurchaseInvoiceStatus;
  journalEntryId: string | null;
  voidJournalEntryId: string | null;
  /** The number printed on the supplier's own invoice; the same one cannot be entered twice for a supplier (spec §102). */
  supplierInvoiceNumber: string | null;
  lines: PurchaseInvoiceLine[];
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

/** How a linked invoice reconciles with what was ordered, accepted and invoiced (spec §21). */
export type PurchaseMatchOutcome = 'NotApplicable' | 'Clean' | 'Variance' | 'Overridden';

export interface OverrideMatchRequest {
  reason: string;
}

export type InvoiceMatchStatus = 'Unmatched' | 'Matched' | 'VarianceQuantity' | 'VariancePrice' | 'VarianceBoth';

/** Inventory's own three-way-match record for a goods receipt (spec §6.10) not yet linked to any
 * purchase invoice -- what LinkGoodsReceiptRequest picks from. */
export interface UnlinkedPurchaseInvoiceReference {
  id: string;
  supplierInvoiceNumber: string;
  invoiceDate: string;
  invoicedAmount: number;
  currency: string | null;
  matchStatus: InvoiceMatchStatus;
}

export interface LinkGoodsReceiptRequest {
  purchaseInvoiceReferenceId: string;
}

export interface CreatePurchaseInvoiceRequest extends InvoiceDiscountRequest {
  supplierId: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  /** Left null, resolved from the "PurchaseInvoicePosted" posting rule (spec §83). */
  payableAccountId: string | null;
  expenseAccountId: string | null;
  /** Input tax account; left null, resolved from the posting rule. Only needed when a line is taxed. */
  taxAccountId: string | null;
  description: string | null;
  supplierInvoiceNumber: string | null;
  lines: PurchaseInvoiceLineRequest[];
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

export interface IssueSupplierDebitNoteRequest {
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export type SupplierDebitNoteStatus = 'Posted' | 'Cancelled';

export interface SupplierDebitNote {
  id: string;
  number: string;
  purchaseInvoiceId: string;
  supplierId: string;
  debitNoteDate: string;
  description: string | null;
  amount: number;
  status: SupplierDebitNoteStatus;
  journalEntryId: string;
  /** The part of the amount that reverses input tax. */
  taxAmount: number;
}

export interface CancelSupplierDebitNoteRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
