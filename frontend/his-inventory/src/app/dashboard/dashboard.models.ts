export interface TopConsumedItem {
  rank: number;
  itemId: string;
  itemCode: string;
  itemName: string;
  totalQuantityIssued: number;
}

export interface TopConsumedItemsReport {
  monthsBack: number;
  warehouseId: string | null;
  items: TopConsumedItem[];
}

export interface MonthlyConsumption {
  year: number;
  month: number;
  totalIssuedQuantity: number;
}

export interface ConsumptionTrendReport {
  monthsBack: number;
  itemId: string | null;
  warehouseId: string | null;
  monthlyTrend: MonthlyConsumption[];
}

export interface WarehouseStockMovement {
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  totalInboundQuantity: number;
  totalOutboundQuantity: number;
  netChange: number;
}

export interface StockMovementByWarehouseReport {
  monthsBack: number;
  warehouses: WarehouseStockMovement[];
}
