/**
 * Exactly one of quantity / quantityInCartons must be set — cartons are converted server-side
 * using the item's units-per-carton factor and rejected if the item has none defined.
 *
 * A purchase-order line may appear on several of these when the delivery arrived split across
 * lots; the server sums them for the over-receipt check, and rejects the same lot twice on one line.
 */
export interface CreateGoodsReceiptLineInput {
  purchaseOrderLineId: string;
  quantity: number | null;
  quantityInCartons: number | null;
  bonusQuantity: number | null;
  lotNumber: string | null;
  expiryDate: string | null;
  manufacturingDate: string | null;
  manufacturerId: string | null;
  countryOfOrigin: string | null;
  locationId: string | null;
  unitCost: number | null;
}

export type ReceiptDiscrepancyType =
  | 'ShortQuantity'
  | 'ExcessQuantity'
  | 'DamagedGoods'
  | 'MissingItem'
  | 'WrongItem'
  | 'PackagingIssue'
  | 'TemperatureDeviation'
  | 'ExpiredOrShortDated'
  | 'DocumentationMissing';

export type ReceiptDiscrepancyResolution =
  | 'Pending'
  | 'AcceptedAsIs'
  | 'ReturnedToSupplier'
  | 'ReplacementRequested'
  | 'CreditRequested'
  | 'WrittenOff'
  | 'Rejected';

export type PackageCondition =
  | 'Intact'
  | 'MinorDamage'
  | 'MajorDamage'
  | 'Wet'
  | 'Opened'
  | 'TemperatureCompromised';

/** `lineIndex` points at a row in the request's own `lines` array; null for a delivery-level problem. */
export interface CreateGoodsReceiptDiscrepancyInput {
  type: ReceiptDiscrepancyType;
  description: string;
  lineIndex: number | null;
  expectedQuantity: number | null;
  actualQuantity: number | null;
  damagedQuantity: number | null;
  recordedTemperatureCelsius: number | null;
}

export interface CreateGoodsReceiptRequest {
  purchaseOrderId: string;
  referenceNumber: string | null;
  lines: CreateGoodsReceiptLineInput[];
  deliveryNoteNumber: string | null;
  invoiceReference: string | null;
  receivingLocationId: string | null;
  packageCondition: PackageCondition;
  packageConditionNote: string | null;
  recordedTemperatureCelsius: number | null;
  coldChainIntact: boolean | null;
  notes: string | null;
  discrepancies: CreateGoodsReceiptDiscrepancyInput[];
}

/** Mirrors the backend StockStatus; received stock lands in PendingInspection, not Available. */
export type StockStatus =
  | 'Available'
  | 'Reserved'
  | 'Quarantine'
  | 'PendingInspection'
  | 'Damaged'
  | 'Expired'
  | 'Rejected'
  | 'InTransit'
  | 'RecallHold';

export interface GoodsReceiptLine {
  id: string;
  purchaseOrderLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantity: number;
  bonusQuantity: number | null;
  unitCost: number | null;
  lotNumber: string | null;
  expiryDate: string | null;
  manufacturingDate: string | null;
  manufacturerId: string | null;
  manufacturerName: string | null;
  countryOfOrigin: string | null;
  locationId: string | null;
  locationName: string | null;
  stockLotId: string | null;
  receivedIntoStatus: StockStatus;
  /** Freight, customs and other charges capitalised per unit by posted landed costs. */
  landedCostPerUnit: number;
  landedUnitCost: number | null;
}

export interface ReceiptDiscrepancy {
  id: string;
  goodsReceiptLineId: string | null;
  itemCode: string | null;
  type: ReceiptDiscrepancyType;
  description: string;
  expectedQuantity: number | null;
  actualQuantity: number | null;
  damagedQuantity: number | null;
  recordedTemperatureCelsius: number | null;
  resolution: ReceiptDiscrepancyResolution;
  resolutionNote: string | null;
  resolvedAt: string | null;
}

export type GoodsReceiptStatus =
  | 'Posted'
  | 'Voided'
  | 'PendingInspection'
  | 'PartiallyInspected'
  | 'Inspected';

export interface GoodsReceipt {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  receivedAt: string;
  referenceNumber: string | null;
  status: GoodsReceiptStatus;
  deliveryNoteNumber: string | null;
  invoiceReference: string | null;
  receivingLocationId: string | null;
  receivingLocationName: string | null;
  receivedByUserId: string | null;
  receivedByUserName: string | null;
  packageCondition: PackageCondition;
  packageConditionNote: string | null;
  recordedTemperatureCelsius: number | null;
  coldChainIntact: boolean | null;
  notes: string | null;
  totalReceivedQuantity: number;
  hasOpenDiscrepancies: boolean;
  lines: GoodsReceiptLine[];
  discrepancies: ReceiptDiscrepancy[];
}

export interface GoodsReceiptSummary {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  receivedAt: string;
  referenceNumber: string | null;
  status: GoodsReceiptStatus;
  deliveryNoteNumber: string | null;
  packageCondition: PackageCondition;
  lineCount: number;
  openDiscrepancyCount: number;
}

export interface ResolveDiscrepancyRequest {
  resolution: ReceiptDiscrepancyResolution;
  resolutionNote: string | null;
}

/** Selectable values for the receiving form, in the order they are offered. */
export const PACKAGE_CONDITIONS: readonly PackageCondition[] = [
  'Intact',
  'MinorDamage',
  'MajorDamage',
  'Wet',
  'Opened',
  'TemperatureCompromised',
];

export const RECEIPT_DISCREPANCY_TYPES: readonly ReceiptDiscrepancyType[] = [
  'ShortQuantity',
  'ExcessQuantity',
  'DamagedGoods',
  'MissingItem',
  'WrongItem',
  'PackagingIssue',
  'TemperatureDeviation',
  'ExpiredOrShortDated',
  'DocumentationMissing',
];

export const RECEIPT_DISCREPANCY_RESOLUTIONS: readonly ReceiptDiscrepancyResolution[] = [
  'AcceptedAsIs',
  'ReturnedToSupplier',
  'ReplacementRequested',
  'CreditRequested',
  'WrittenOff',
  'Rejected',
];
