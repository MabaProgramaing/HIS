export interface TopConsumedItem {
  rank: number;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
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
  warehouseArabicName: string | null;
  totalInboundQuantity: number;
  totalOutboundQuantity: number;
  netChange: number;
}

export interface StockMovementByWarehouseReport {
  monthsBack: number;
  warehouses: WarehouseStockMovement[];
}

// ---- Dashboard v2 (HIS-061) --------------------------------------------------------------------

export type DashboardTileKey =
  | 'stockOuts'
  | 'belowMin'
  | 'expiring'
  | 'quarantined'
  | 'openRecalls'
  | 'overduePurchaseOrders'
  | 'pendingReceipts';

/** One tile: what it counts, how many, and the list that answers it (route + the filters it should open with). */
export interface DashboardTile {
  key: DashboardTileKey;
  count: number;
  route: string;
  queryParams: Record<string, string>;
}

/** One of the caller's inventory alerts (HIS-041), newest first. */
export interface DashboardAlert {
  id: string;
  title: string;
  body: string;
  deepLink: string | null;
  createdAt: string;
  readAt: string | null;
}

export interface DashboardOverview {
  tiles: DashboardTile[];
  alerts: DashboardAlert[];
  expiringWithinDays: number;
  generatedAt: string;
}

export type StockCoverStatus = 'Unknown' | 'Covered' | 'Tight' | 'Short';

export interface CoverHeatmapAxis {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
}

export interface CoverHeatmapCell {
  warehouseId: string;
  categoryId: string;
  coverDays: number | null;
  onHand: number;
  averageDailyConsumption: number;
  itemCount: number;
  status: StockCoverStatus;
}

export interface CoverHeatmap {
  warehouses: CoverHeatmapAxis[];
  categories: CoverHeatmapAxis[];
  cells: CoverHeatmapCell[];
  windowDays: number;
}
