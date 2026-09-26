export type PurchaseOrderStatus =
  | 'Draft'
  | 'Submitted'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Sent'
  | 'SupplierConfirmed'
  | 'PartiallyReceived'
  | 'Received'
  | 'FullyReceived'
  | 'Closed'
  | 'Cancelled';

export type TagSeverity = 'secondary' | 'info' | 'success' | 'warn' | 'danger';

/** PrimeNG p-tag severity per purchase-order status, shared by the list and detail views. */
export const PURCHASE_ORDER_STATUS_SEVERITY: Record<PurchaseOrderStatus, TagSeverity> = {
  Draft: 'secondary',
  Submitted: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'info',
  Sent: 'info',
  SupplierConfirmed: 'info',
  PartiallyReceived: 'warn',
  Received: 'success',
  FullyReceived: 'success',
  Closed: 'secondary',
  Cancelled: 'danger',
};

export interface PurchaseOrderLine {
  id: string;
  itemId: string;
  itemCode: string;
  orderedQuantity: number;
  receivedQuantity: number;
  bonusQuantity: number | null;
  unitCost: number | null;
}

export interface PurchaseOrder {
  id: string;
  number: string;
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  status: PurchaseOrderStatus;
  createdAt: string;
  lines: PurchaseOrderLine[];
}

export interface PurchaseOrderSummary {
  id: string;
  number: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  status: PurchaseOrderStatus;
  createdAt: string;
}

/**
 * Exactly one of orderedQuantity / orderedQuantityInCartons must be set — cartons are converted
 * server-side using the item's units-per-carton factor and rejected if the item has none defined.
 */
export interface CreatePurchaseOrderLineInput {
  itemId: string;
  orderedQuantity: number | null;
  orderedQuantityInCartons: number | null;
  bonusQuantity: number | null;
  /** The awarded quotation price (HIS-068); the server accepts it as the line's unit cost. */
  unitCost?: number | null;
}

export interface CreatePurchaseOrderRequest {
  supplierId: string;
  warehouseId: string;
  lines: CreatePurchaseOrderLineInput[];
}

export interface UpdatePurchaseOrderRequest {
  id: string;
  supplierId: string;
  warehouseId: string;
}

/** Exactly one of orderedQuantity / orderedQuantityInCartons must be set, mirroring line creation. */
export interface PurchaseOrderLineInput {
  itemId: string;
  orderedQuantity: number | null;
  orderedQuantityInCartons: number | null;
  bonusQuantity: number | null;
}

export interface AddPurchaseOrderLineRequest extends PurchaseOrderLineInput {
  purchaseOrderId: string;
}

export interface UpdatePurchaseOrderLineRequest {
  purchaseOrderId: string;
  lineId: string;
  orderedQuantity: number | null;
  orderedQuantityInCartons: number | null;
  bonusQuantity: number | null;
}

export type SupplierConfirmationOutcome = 'Confirmed' | 'PartiallyConfirmed' | 'Unavailable' | 'SubstituteProposed';

export const SUPPLIER_CONFIRMATION_OUTCOMES: SupplierConfirmationOutcome[] = [
  'Confirmed',
  'PartiallyConfirmed',
  'Unavailable',
  'SubstituteProposed',
];

export interface PurchaseOrderDeliverySchedule {
  id: string;
  purchaseOrderLineId: string;
  quantity: number;
  requestedDate: string;
  confirmedDate: string | null;
  dueDate: string;
  note: string | null;
}

export interface PurchaseOrderAmendment {
  id: string;
  amendmentNumber: number;
  changeSummary: string;
  reason: string | null;
  amendedByUserId: string | null;
  amendedAt: string;
}

export interface SupplierConfirmationLine {
  id: string;
  purchaseOrderLineId: string;
  outcome: SupplierConfirmationOutcome;
  confirmedQuantity: number;
  expectedDeliveryDate: string | null;
  substituteDescription: string | null;
  note: string | null;
}

export interface SupplierConfirmation {
  id: string;
  purchaseOrderId: string;
  confirmationDate: string;
  supplierReference: string | null;
  note: string | null;
  createdAt: string;
  lines: SupplierConfirmationLine[];
}

export interface PurchaseOrderLineOpenQuantity {
  lineId: string;
  itemId: string;
  itemCode: string;
  orderedQuantity: number;
  receivedQuantity: number;
  rejectedQuantity: number;
  returnedQuantity: number;
  openQuantity: number;
}

export interface PurchaseOrderLifecycle {
  id: string;
  number: string;
  status: PurchaseOrderStatus;
  sourceRequisitionId: string | null;
  sourceQuotationId: string | null;
  currency: string | null;
  paymentTerms: string | null;
  deliveryTerms: string | null;
  taxPercent: number | null;
  discountPercent: number | null;
  totalOpenQuantity: number;

  /** Line value before the order's own discount and tax. */
  grossTotal: number;
  discountAmount: number;
  taxAmount: number;

  /** What the supplier should invoice: discount first, then tax on the remainder. */
  netTotal: number;
  closureExplanation: string | null;
  sentAt: string | null;
  closedAt: string | null;
  lines: PurchaseOrderLineOpenQuantity[];
  deliverySchedules: PurchaseOrderDeliverySchedule[];
  amendments: PurchaseOrderAmendment[];
  confirmations: SupplierConfirmation[];
}
