export type InventoryTransactionType =
  | 'OpeningBalance'
  | 'Receipt'
  | 'Issue'
  | 'PositiveAdjustment'
  | 'NegativeAdjustment'
  | 'TransferOut'
  | 'TransferIn';

export interface InventoryTransaction {
  id: string;
  type: InventoryTransactionType;
  itemId: string;
  itemCode: string;
  warehouseId: string;
  warehouseCode: string;
  locationId: string | null;
  quantity: number;
  referenceNumber: string | null;
  reasonCode: string | null;
  reversalOfTransactionId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  createdAt: string;
  createdBy: string | null;
}

export interface StockAvailability {
  itemId: string;
  warehouseId: string;
  onHand: number;
  reserved: number;
  unavailable: number;
  available: number;
}

export interface StockBalance {
  itemId: string;
  warehouseId: string;
  quantityOnHand: number;
}

export interface StockOverviewLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  quantityOnHand: number;
}

export type ShortageSeverity = 'Critical' | 'High' | 'Medium' | 'Low';

export interface SuggestedSupplier {
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  lastOrderedAt: string;
  orderCount: number;
  totalQuantityOrdered: number;
  isPrimary: boolean;
}

export interface WarehouseShortageLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  quantityOnHand: number;
  minQuantity: number;
  shortageQuantity: number;
  severity: ShortageSeverity;
  suggestedSuppliers: SuggestedSupplier[];
}

export interface WarehouseShortageSummary {
  totalRows: number;
  criticalCount: number;
  highCount: number;
  mediumCount: number;
  lowCount: number;
  totalShortageQuantity: number;
}

export interface WarehouseShortageReport {
  summary: WarehouseShortageSummary;
  lines: WarehouseShortageLine[];
}

export interface MonthlyMovement {
  year: number;
  month: number;
  receivedQuantity: number;
  issuedQuantity: number;
  adjustedQuantity: number;
  endOfMonthBalance: number;
}

export interface WarehouseMovementBreakdown {
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  quantityOnHand: number;
  periodReceived: number;
  periodIssued: number;
}

export interface ItemMovementAnalysis {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  monthsAnalyzed: number;
  currentStockOnHand: number;
  averageDailyIssueQuantity: number;
  daysOfStockRemaining: number | null;
  turnoverRate: number;
  totalIssuedInPeriod: number;
  totalReceivedInPeriod: number;
  periodOverPeriodIssueTrendPercent: number;
  peakIssueMonth: number | null;
  peakIssueYear: number | null;
  peakIssueQuantity: number;
  monthlyBreakdown: MonthlyMovement[];
  warehouseBreakdown: WarehouseMovementBreakdown[];
}

export interface IssueLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  quantity: number;
  referenceNumber: string | null;
  reasonCode: string | null;
  destinationWarehouseId: string | null;
  destinationWarehouseCode: string | null;
  destinationWarehouseName: string | null;
  destinationWarehouseArabicName: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  createdAt: string;
  createdBy: string | null;
}

export interface PostInventoryTransactionRequest {
  type: InventoryTransactionType;
  itemId: string;
  warehouseId: string;
  quantity: number;
  locationId: string | null;
  referenceNumber: string | null;
  reasonCode: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  destinationWarehouseId?: string | null;
}

export interface ExpiringStockLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  lotNumber: string | null;
  expiryDate: string;
  daysUntilExpiry: number;
  quantityOnHand: number;
}

export interface ExpiringStockReport {
  totalRows: number;
  lines: ExpiringStockLine[];
}

export interface StockValuationLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  quantityOnHand: number;
  unitCost: number | null;
  estimatedValue: number | null;
  hasKnownCost: boolean;
  costMethod: CostMethod | null;
}

/** How a line was valued. Shown per row so the number can explain itself. */
export type CostMethod = 'WeightedAverage' | 'Fifo' | 'ReceiptCost';

export interface StockValuationSummary {
  totalRows: number;
  rowsWithKnownCost: number;
  rowsWithUnknownCost: number;
  totalEstimatedValue: number;
  rowsOnWeightedAverage: number;
  rowsOnLastReceiptPrice: number;
}

/**
 * isApproximate is true only while some lines still fall back to the last receipt price, which
 * happens for stock received before costing existed. Once every line is on the maintained weighted
 * average the report is exact, and the banner should say so rather than warning out of habit.
 */
export interface StockValuationReport {
  summary: StockValuationSummary;
  lines: StockValuationLine[];
  isApproximate: boolean;
  approximationNote: string;
}
