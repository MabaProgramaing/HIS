export interface Supplier {
  id: string;
  code: string;
  name: string;
  email: string | null;
  paymentTermsDays: number;
  isActive: boolean;
  procurementStatus: SupplierProcurementStatus;
  procurementStatusReason: string | null;
  /** The most that may be owed to this supplier at once (spec §122); null means no limit. */
  purchaseLimit: number | null;
  /** What is owed to this supplier right now, in the base currency, to read against the limit. */
  openPayables: number;
  /** The currency the supplier invoices in by default (spec §44); null means the base currency. */
  currencyCode: string | null;
}

/** Whether the business is currently willing to buy from, and pay, a supplier (spec §122). */
export type SupplierProcurementStatus = 'Approved' | 'OnHold' | 'Blacklisted';

export interface SetProcurementStatusRequest {
  status: SupplierProcurementStatus;
  reason: string | null;
}

/** Spec §123 Invoice Accuracy: how often what a supplier bills agrees with what they delivered. */
export interface SupplierInvoiceAccuracy {
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  invoicesConsidered: number;
  linked: number;
  cleanMatches: number;
  overridden: number;
  openVariances: number;
  accuracyPercent: number | null;
}

export interface CreateSupplierRequest {
  code: string;
  name: string;
  email: string | null;
  paymentTermsDays: number;
}
