export type PurchaseInvoiceStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled' | 'Paid' | 'PartiallyPaid';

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
  matchOutcome: PurchaseMatchOutcome;
  matchDetail: string | null;
  matchOverrideReason: string | null;
  matchOverriddenBy: string | null;
  amount: number;
  amountPaid: number;
  amountCredited: number;
  balance: number;
  status: PurchaseInvoiceStatus;
  journalEntryId: string | null;
  voidJournalEntryId: string | null;
  /** The number printed on the supplier's own invoice; the same one cannot be entered twice for a supplier (spec §102). */
  supplierInvoiceNumber: string | null;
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

export interface CreatePurchaseInvoiceRequest {
  supplierId: string;
  fiscalPeriodId: string;
  invoiceDate: string;
  /** Left null, resolved from the "PurchaseInvoicePosted" posting rule (spec §83). */
  payableAccountId: string | null;
  expenseAccountId: string | null;
  amount: number;
  description: string | null;
  supplierInvoiceNumber: string | null;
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
}

export interface CancelSupplierDebitNoteRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
