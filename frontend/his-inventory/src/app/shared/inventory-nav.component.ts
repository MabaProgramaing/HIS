import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { InventoryAlertsService } from './inventory-alerts.service';

/**
 * Phase 36: Warehouse Shortages and Expiring Stock carry a live count badge sourced from
 * InventoryAlertsService (itself backed by the existing on-demand reports' cheap totalRows fields --
 * no new backend endpoint). The service fetches once per app session; this component just reads its
 * signals, so navigating between the ~27 pages that render this nav does not re-fetch each time.
 *
 * Phase 39: nav labels are resolved via TranslateService.instant() rather than the `| translate`
 * pipe -- ModuleNavItem (shared with his-hr) takes a plain `label: string`, so the translation has
 * to happen here, in the `computed`, which re-runs whenever TranslateService's `currentLang` signal
 * changes (read via `.instant()` inside the computed body keeps it reactive to language switches).
 */
@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items()" />`,
})
export class InventoryNavComponent {
  private readonly alertsService = inject(InventoryAlertsService);
  private readonly translate = inject(TranslateService);

  private readonly staticItems: { key: string; icon: string; routerLink: string }[] = [
    { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard' },
    { key: 'nav.items', icon: 'pi-box', routerLink: '/items' },
    { key: 'nav.categoriesAndUom', icon: 'pi-tags', routerLink: '/item-master-data' },
    { key: 'nav.warehouses', icon: 'pi-warehouse', routerLink: '/warehouses' },
    { key: 'nav.suppliers', icon: 'pi-truck', routerLink: '/suppliers' },
    { key: 'nav.manufacturers', icon: 'pi-building', routerLink: '/manufacturers' },
    { key: 'nav.requisitions', icon: 'pi-file-edit', routerLink: '/requisitions' },
    { key: 'nav.rfqs', icon: 'pi-send', routerLink: '/rfqs' },
    { key: 'nav.purchaseOrders', icon: 'pi-shopping-cart', routerLink: '/purchase-orders' },
    { key: 'nav.goodsReceipts', icon: 'pi-inbox', routerLink: '/goods-receipts' },
    { key: 'nav.procedureTemplates', icon: 'pi-list-check', routerLink: '/procedure-templates' },
    { key: 'nav.consumptionReport', icon: 'pi-user', routerLink: '/consumption-report' },
    { key: 'nav.traceExplorer', icon: 'pi-sitemap', routerLink: '/trace' },
    { key: 'nav.departmentRequisitions', icon: 'pi-file-import', routerLink: '/department-requisitions' },
    { key: 'nav.picking', icon: 'pi-shopping-bag', routerLink: '/pick-lists' },
    { key: 'nav.pickingPolicies', icon: 'pi-sort-amount-down', routerLink: '/picking-policies' },
    { key: 'nav.stockTransfers', icon: 'pi-truck', routerLink: '/stock-transfers' },
    { key: 'nav.reservations', icon: 'pi-bookmark', routerLink: '/reservations' },
    { key: 'nav.qualityInspections', icon: 'pi-verified', routerLink: '/quality-inspections' },
    { key: 'nav.quarantine', icon: 'pi-ban', routerLink: '/quarantine' },
    { key: 'nav.supplierReturns', icon: 'pi-replay', routerLink: '/supplier-returns' },
    { key: 'nav.returns', icon: 'pi-undo', routerLink: '/returns' },
    { key: 'nav.disposals', icon: 'pi-trash', routerLink: '/disposals' },
    { key: 'nav.recalls', icon: 'pi-megaphone', routerLink: '/recalls' },
    { key: 'nav.invoiceMatching', icon: 'pi-file-check', routerLink: '/invoice-matching' },
    { key: 'nav.warehouseTransfers', icon: 'pi-arrow-right-arrow-left', routerLink: '/warehouse-transfers' },
    { key: 'nav.cycleCounts', icon: 'pi-list-check', routerLink: '/cycle-counts' },
    { key: 'nav.adjustments', icon: 'pi-sliders-h', routerLink: '/adjustments' },
    { key: 'nav.issues', icon: 'pi-arrow-up-right', routerLink: '/issues' },
    { key: 'nav.stockOverview', icon: 'pi-chart-bar', routerLink: '/stock-overview' },
    { key: 'nav.warehouseShortages', icon: 'pi-exclamation-triangle', routerLink: '/warehouse-shortages' },
    { key: 'nav.expiringStock', icon: 'pi-calendar-times', routerLink: '/expiring-stock' },
    { key: 'nav.stockValuation', icon: 'pi-wallet', routerLink: '/stock-valuation' },
    { key: 'nav.ledger', icon: 'pi-book', routerLink: '/ledger' },
    { key: 'nav.activityLog', icon: 'pi-history', routerLink: '/audit-log' },
    { key: 'nav.integration', icon: 'pi-sync', routerLink: '/integration' },
  ];

  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Reading currentLang() makes this computed re-run on language switch.
    this.translate.currentLang();
    return this.staticItems.map((item) => {
      const label = this.translate.instant(item.key);
      if (item.routerLink === '/warehouse-shortages') {
        return { label, icon: item.icon, routerLink: item.routerLink, badge: this.alertsService.shortageCount() || undefined };
      }
      if (item.routerLink === '/expiring-stock') {
        return { label, icon: item.icon, routerLink: item.routerLink, badge: this.alertsService.expiringStockCount() || undefined };
      }
      return { label, icon: item.icon, routerLink: item.routerLink };
    });
  });

  constructor() {
    this.alertsService.ensureLoaded();
  }
}
