import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ConsumptionTrendReport,
  CoverHeatmap,
  DashboardOverview,
  StockMovementByWarehouseReport,
  TopConsumedItemsReport,
} from './dashboard.models';

/**
 * Thin client for the Phase 20 InventoryDashboardController analytics endpoints. Mirrors the
 * other feature services' plain-ApiClient-wrapper pattern (see LedgerService) rather than
 * introducing a new HTTP abstraction.
 */
@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly apiClient = inject(ApiClient);

  getTopConsumedItems(top = 10, monthsBack = 3, warehouseId: string | null = null): Observable<TopConsumedItemsReport> {
    return this.apiClient.get<TopConsumedItemsReport>('/inventory/dashboard/top-consumed-items', {
      top,
      monthsBack,
      warehouseId: warehouseId ?? undefined,
    });
  }

  getConsumptionTrend(
    monthsBack = 12,
    itemId: string | null = null,
    warehouseId: string | null = null,
  ): Observable<ConsumptionTrendReport> {
    return this.apiClient.get<ConsumptionTrendReport>('/inventory/dashboard/consumption-trend', {
      monthsBack,
      itemId: itemId ?? undefined,
      warehouseId: warehouseId ?? undefined,
    });
  }

  getStockMovementByWarehouse(monthsBack = 3): Observable<StockMovementByWarehouseReport> {
    return this.apiClient.get<StockMovementByWarehouseReport>('/inventory/dashboard/stock-movement-by-warehouse', {
      monthsBack,
    });
  }

  /** The seven "what needs me today" tiles and the caller's newest alerts, in one request (HIS-061). */
  getOverview(expiringWithinDays = 30, alertLimit = 20, warehouseId: string | null = null): Observable<DashboardOverview> {
    return this.apiClient.get<DashboardOverview>('/inventory/dashboard/overview', {
      expiringWithinDays,
      alertLimit,
      warehouseId: warehouseId ?? undefined,
    });
  }

  /** Days of cover per warehouse and item category (HIS-052 grouped for the heatmap). */
  getCoverHeatmap(windowDays = 30): Observable<CoverHeatmap> {
    return this.apiClient.get<CoverHeatmap>('/inventory/dashboard/cover-heatmap', { windowDays });
  }
}
