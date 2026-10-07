export interface StockAgingBucket {
  label: string;
  quantity: number;
  /** Null when the item has never been received at a recorded cost — not zero. */
  value: number | null;
}

export interface StockAgingLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  quantityOnHand: number;
  unitCost: number | null;
  totalValue: number | null;
  oldestReceiptAgeDays: number;
  buckets: StockAgingBucket[];
}

export interface StockAgingReport {
  lines: StockAgingLine[];
  totalValue: number;
  valueOverNinetyDays: number;
}

export interface InventoryTurnoverLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  categoryId: string | null;
  categoryName: string | null;
  consumedQuantity: number;
  averageStockOnHand: number;
  /** Null means the item was not stocked at all — a different finding from a turnover of zero. */
  turnoverRatio: number | null;
  daysOfStockRemaining: number | null;
}

export interface InventoryTurnoverReport {
  periodStart: string;
  periodEnd: string;
  lines: InventoryTurnoverLine[];
}

export interface PurchaseAnalysisLine {
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  orderCount: number;
  lineCount: number;
  orderedQuantity: number;
  receivedQuantity: number;
  totalValue: number;
  averageUnitPrice: number | null;
  /** Measured from order to first receipt, not the lead time the supplier record promises. */
  averageLeadTimeDays: number | null;
  linesWithPriceVariance: number;
}

export interface PurchaseAnalysisReport {
  periodStart: string;
  periodEnd: string;
  lines: PurchaseAnalysisLine[];
  totalValue: number;
}

export interface OpenCommitment {
  documentType: string;
  documentId: string;
  number: string;
  status: string;
  supplierId: string | null;
  supplierName: string | null;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  orderedQuantity: number;
  receivedQuantity: number;
  remainingQuantity: number;
  remainingValue: number | null;
  createdAt: string;
}

export interface OpenCommitmentsReport {
  lines: OpenCommitment[];
  totalRemainingValue: number;
  openRequisitionCount: number;
  openPurchaseOrderCount: number;
}
