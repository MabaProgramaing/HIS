export type InvoiceMatchStatus = 'Unmatched' | 'Matched' | 'VarianceQuantity' | 'VariancePrice' | 'VarianceBoth';

export interface PurchaseInvoiceReference {
  id: string;
  purchaseOrderId: string;
  goodsReceiptId: string | null;
  goodsReceiptNumber: string | null;
  supplierInvoiceNumber: string;
  invoiceDate: string;
  invoicedQuantity: number;
  invoicedAmount: number;
  currency: string | null;
  quantityTolerance: number;
  priceTolerance: number;
  matchStatus: InvoiceMatchStatus;
  notes: string | null;
}

/** Received and accepted are separate: goods can arrive and still fail inspection. */
export interface ThreeWayMatchLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  orderedQuantity: number;
  receivedQuantity: number;
  acceptedQuantity: number;
  orderedAmount: number;
  acceptedAmount: number;
  quantityVariance: number;
  amountVariance: number;
}

export interface ThreeWayMatch {
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  currency: string | null;
  totalOrderedQuantity: number;
  totalReceivedQuantity: number;
  totalAcceptedQuantity: number;
  totalInvoicedQuantity: number;
  totalOrderedAmount: number;
  totalAcceptedAmount: number;
  totalInvoicedAmount: number;
  quantityVariance: number;
  amountVariance: number;
  hasVariance: boolean;
  lines: ThreeWayMatchLine[];
  invoices: PurchaseInvoiceReference[];
}

export interface MatchingWorklistItem {
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  readyReceiptCount: number;
  acceptedQuantity: number;
  invoicedQuantity: number;
  invoiceCount: number;
  hasVariance: boolean;
}

export interface CaptureInvoiceReferenceRequest {
  purchaseOrderId: string;
  supplierInvoiceNumber: string;
  invoiceDate: string;
  invoicedQuantity: number;
  invoicedAmount: number;
  goodsReceiptId: string | null;
  currency: string | null;
  quantityTolerance: number;
  priceTolerance: number;
  notes: string | null;
}
