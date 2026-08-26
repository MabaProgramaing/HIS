import { Injectable, inject, signal } from '@angular/core';
import { LedgerService } from '../ledger/ledger.service';

/**
 * In-app-only proactive alert counts for Warehouse Shortages and Expiring Stock (Phase 36).
 * Both counts come straight off the existing on-demand reports' cheap `totalRows`/`summary.totalRows`
 * fields -- no new backend endpoint, no push/email/scheduler. Fetched once per app session (first
 * component that asks triggers the load; subsequent asks reuse the cached signals) so the ~27 pages
 * that render InventoryNavComponent don't each fire their own request on every navigation.
 */
@Injectable({ providedIn: 'root' })
export class InventoryAlertsService {
  private readonly ledgerService = inject(LedgerService);
  private loaded = false;

  readonly shortageCount = signal(0);
  readonly expiringStockCount = signal(0);

  ensureLoaded(): void {
    if (this.loaded) {
      return;
    }
    this.loaded = true;

    this.ledgerService.getWarehouseShortages(null, null).subscribe({
      next: (report) => this.shortageCount.set(report.summary.totalRows),
      error: () => this.shortageCount.set(0),
    });

    this.ledgerService.getExpiringStock(null, 90, null).subscribe({
      next: (report) => this.expiringStockCount.set(report.totalRows),
      error: () => this.expiringStockCount.set(0),
    });
  }
}
