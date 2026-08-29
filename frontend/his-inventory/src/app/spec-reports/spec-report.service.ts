import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  InventoryTurnoverReport,
  OpenCommitmentsReport,
  PurchaseAnalysisReport,
  StockAgingReport,
} from './spec-report.models';

@Injectable({ providedIn: 'root' })
export class SpecReportService {
  private readonly apiClient = inject(ApiClient);

  getStockAging(warehouseId: string | null): Observable<StockAgingReport> {
    return this.apiClient.get<StockAgingReport>('/inventory/reports/stock-aging', {
      warehouseId: warehouseId ?? undefined,
    });
  }

  getInventoryTurnover(
    periodStart: string,
    periodEnd: string,
    warehouseId: string | null,
  ): Observable<InventoryTurnoverReport> {
    return this.apiClient.get<InventoryTurnoverReport>('/inventory/reports/inventory-turnover', {
      periodStart,
      periodEnd,
      warehouseId: warehouseId ?? undefined,
    });
  }

  getPurchaseAnalysis(
    periodStart: string,
    periodEnd: string,
    supplierId: string | null,
  ): Observable<PurchaseAnalysisReport> {
    return this.apiClient.get<PurchaseAnalysisReport>('/inventory/reports/purchase-analysis', {
      periodStart,
      periodEnd,
      supplierId: supplierId ?? undefined,
    });
  }

  getOpenCommitments(supplierId: string | null): Observable<OpenCommitmentsReport> {
    return this.apiClient.get<OpenCommitmentsReport>('/inventory/reports/open-commitments', {
      supplierId: supplierId ?? undefined,
    });
  }
}
