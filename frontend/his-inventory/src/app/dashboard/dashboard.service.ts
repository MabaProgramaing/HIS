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

  /**
   * The window and the row count are the SERVER's to choose (HIS-194).
   *
   * These parameters used to default to 10 and 3 here, retyped from
   * `GetTopConsumedItemsQueryHandler`, which clamps to the same pair -- two independent literals that
   * agreed by coincidence and would have drifted the first time either moved. Omitting a parameter now
   * sends nothing (`toHttpParams` drops `undefined`), the handler applies its own default, and the
   * response says which window it used. There is one default, and it is the server's.
   */
  getTopConsumedItems(top?: number, monthsBack?: number, warehouseId: string | null = null): Observable<TopConsumedItemsReport> {
    return this.apiClient.get<TopConsumedItemsReport>('/inventory/dashboard/top-consumed-items', {
      top,
      monthsBack,
      warehouseId: warehouseId ?? undefined,
    });
  }

  /** As above: omit `monthsBack` and the handler's own default (12) is the only one that exists. */
  getConsumptionTrend(
    monthsBack?: number,
    itemId: string | null = null,
    warehouseId: string | null = null,
  ): Observable<ConsumptionTrendReport> {
    return this.apiClient.get<ConsumptionTrendReport>('/inventory/dashboard/consumption-trend', {
      monthsBack,
      itemId: itemId ?? undefined,
      warehouseId: warehouseId ?? undefined,
    });
  }

  /** As above: omit `monthsBack` and the handler's own default (3) is the only one that exists. */
  getStockMovementByWarehouse(monthsBack?: number): Observable<StockMovementByWarehouseReport> {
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
