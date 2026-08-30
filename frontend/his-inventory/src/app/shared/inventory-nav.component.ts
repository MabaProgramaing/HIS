import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { InventoryAlertsService } from './inventory-alerts.service';

interface InventoryNavEntry {
  key: string;
  icon: string;
  routerLink: string;
  /** Translation key of the section heading this item opens; only the first item of a section carries it. */
  groupKey?: string;
}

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
 *
 * The links are ordered by where they sit in the supply chain -- master data, then buying, then
 * receiving, then what happens to stock once it is in -- and each section collapses, because
 * twenty-six equally-weighted links is a wall rather than a menu.
 */
@Component({
  selector: 'his-inventory-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `
    <gl-module-nav
      [items]="items()"
      [searchPlaceholder]="searchText().placeholder"
      [noResultsLabel]="searchText().noResults"
      [clearLabel]="searchText().clear"
    />
  `,
})
export class InventoryNavComponent {
  private readonly alertsService = inject(InventoryAlertsService);
  private readonly translate = inject(TranslateService);

  private readonly staticItems: InventoryNavEntry[] = [
    { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard', groupKey: 'navGroup.overview' },
    { key: 'nav.stockOverview', icon: 'pi-chart-bar', routerLink: '/stock-overview' },

    { key: 'nav.items', icon: 'pi-box', routerLink: '/items', groupKey: 'navGroup.masterData' },
    { key: 'nav.categoriesAndUom', icon: 'pi-tags', routerLink: '/item-master-data' },
    { key: 'nav.barcodes', icon: 'pi-qrcode', routerLink: '/barcodes' },
    { key: 'nav.warehouses', icon: 'pi-warehouse', routerLink: '/warehouses' },
    { key: 'nav.suppliers', icon: 'pi-truck', routerLink: '/suppliers' },
    { key: 'nav.supplierScorecards', icon: 'pi-star', routerLink: '/supplier-scorecards' },
    { key: 'nav.manufacturers', icon: 'pi-building', routerLink: '/manufacturers' },
    { key: 'nav.procedureTemplates', icon: 'pi-list-check', routerLink: '/procedure-templates' },

    { key: 'nav.requisitions', icon: 'pi-file-edit', routerLink: '/requisitions', groupKey: 'navGroup.procurement' },
    { key: 'nav.rfqs', icon: 'pi-send', routerLink: '/rfqs' },
    { key: 'nav.supplierContracts', icon: 'pi-file-edit', routerLink: '/supplier-contracts' },
    { key: 'nav.purchaseOrders', icon: 'pi-shopping-cart', routerLink: '/purchase-orders' },
    { key: 'nav.invoiceMatching', icon: 'pi-file-check', routerLink: '/invoice-matching' },

    { key: 'nav.goodsReceipts', icon: 'pi-inbox', routerLink: '/goods-receipts', groupKey: 'navGroup.receivingQuality' },
    { key: 'nav.qualityInspections', icon: 'pi-verified', routerLink: '/quality-inspections' },
    { key: 'nav.quarantine', icon: 'pi-ban', routerLink: '/quarantine' },
    { key: 'nav.supplierReturns', icon: 'pi-replay', routerLink: '/supplier-returns' },

    { key: 'nav.issues', icon: 'pi-arrow-up-right', routerLink: '/issues', groupKey: 'navGroup.stockMovement' },
    { key: 'nav.departmentRequisitions', icon: 'pi-file-import', routerLink: '/department-requisitions' },
    { key: 'nav.picking', icon: 'pi-shopping-bag', routerLink: '/pick-lists' },
    { key: 'nav.pickingPolicies', icon: 'pi-sort-amount-down', routerLink: '/picking-policies' },
    { key: 'nav.stockTransfers', icon: 'pi-truck', routerLink: '/stock-transfers' },
    { key: 'nav.warehouseTransfers', icon: 'pi-arrow-right-arrow-left', routerLink: '/warehouse-transfers' },
    { key: 'nav.reservations', icon: 'pi-bookmark', routerLink: '/reservations' },

    { key: 'nav.cycleCounts', icon: 'pi-list-check', routerLink: '/cycle-counts', groupKey: 'navGroup.stockControl' },
    { key: 'nav.adjustments', icon: 'pi-sliders-h', routerLink: '/adjustments' },
    { key: 'nav.returns', icon: 'pi-undo', routerLink: '/returns' },
    { key: 'nav.disposals', icon: 'pi-trash', routerLink: '/disposals' },
    { key: 'nav.recalls', icon: 'pi-megaphone', routerLink: '/recalls' },
    { key: 'nav.consignment', icon: 'pi-handshake', routerLink: '/consignment' },
    { key: 'nav.replenishment', icon: 'pi-chart-line', routerLink: '/replenishment' },

    { key: 'nav.warehouseShortages', icon: 'pi-exclamation-triangle', routerLink: '/warehouse-shortages', groupKey: 'navGroup.monitoring' },
    { key: 'nav.expiringStock', icon: 'pi-calendar-times', routerLink: '/expiring-stock' },
    { key: 'nav.coldChain', icon: 'pi-sun', routerLink: '/cold-chain' },
    { key: 'nav.stockValuation', icon: 'pi-wallet', routerLink: '/stock-valuation' },
    { key: 'nav.specReports', icon: 'pi-chart-bar', routerLink: '/spec-reports' },
    { key: 'nav.ledger', icon: 'pi-book', routerLink: '/ledger' },

    { key: 'nav.analytics', icon: 'pi-chart-line', routerLink: '/analytics', groupKey: 'navGroup.analysis' },
    { key: 'nav.classification', icon: 'pi-sort-amount-down', routerLink: '/classification' },
    { key: 'nav.consumptionReport', icon: 'pi-user', routerLink: '/consumption-report' },
    { key: 'nav.traceExplorer', icon: 'pi-sitemap', routerLink: '/trace' },
    { key: 'nav.activityLog', icon: 'pi-history', routerLink: '/audit-log' },
    { key: 'nav.integration', icon: 'pi-sync', routerLink: '/integration' },
  ];

  protected readonly searchText = computed(() => {
    this.translate.currentLang();

    return {
      placeholder: this.translate.instant('navSearch.placeholder'),
      noResults: this.translate.instant('navSearch.noResults'),
      clear: this.translate.instant('navSearch.clear'),
    };
  });

  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Reading currentLang() makes this computed re-run on language switch.
    this.translate.currentLang();

    return this.staticItems.map((item) => ({
      label: this.translate.instant(item.key),
      icon: item.icon,
      routerLink: item.routerLink,
      group: item.groupKey ? this.translate.instant(item.groupKey) : undefined,
      badge: this.badgeFor(item.routerLink),
    }));
  });

  constructor() {
    this.alertsService.ensureLoaded();
  }

  private badgeFor(routerLink: string): number | undefined {
    if (routerLink === '/warehouse-shortages') {
      return this.alertsService.shortageCount() || undefined;
    }

    if (routerLink === '/expiring-stock') {
      return this.alertsService.expiringStockCount() || undefined;
    }

    return undefined;
  }
}
