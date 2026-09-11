import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem, PermissionService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { InventoryAlertsService } from './inventory-alerts.service';

interface InventoryNavEntry {
  key: string;
  icon: string;
  routerLink: string;
  /**
   * Permission code the route itself guards. The link is hidden without it, because a menu full
   * of entries that 403 is worse than a shorter menu.
   */
  permission: string;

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
  private readonly permissionService = inject(PermissionService);

  private readonly staticItems: InventoryNavEntry[] = [
    { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard', permission: 'inventory:dashboard:read', groupKey: 'navGroup.overview' },
    { key: 'nav.stockOverview', icon: 'pi-chart-bar', routerLink: '/stock-overview', permission: 'inventory:reports:read' },

    { key: 'nav.items', icon: 'pi-box', routerLink: '/items', permission: 'inventory:items:read', groupKey: 'navGroup.masterData' },
    { key: 'nav.categoriesAndUom', icon: 'pi-tags', routerLink: '/item-master-data', permission: 'inventory:item-categories:read' },
    { key: 'nav.barcodes', icon: 'pi-qrcode', routerLink: '/barcodes', permission: 'inventory:barcodes:read' },
    { key: 'nav.rfid', icon: 'pi-wifi', routerLink: '/rfid', permission: 'inventory:rfid:read' },
    { key: 'nav.warehouses', icon: 'pi-warehouse', routerLink: '/warehouses', permission: 'inventory:warehouses:read' },
    { key: 'nav.suppliers', icon: 'pi-truck', routerLink: '/suppliers', permission: 'inventory:suppliers:read' },
    { key: 'nav.supplierScorecards', icon: 'pi-star', routerLink: '/supplier-scorecards', permission: 'inventory:suppliers:scorecard' },
    { key: 'nav.manufacturers', icon: 'pi-building', routerLink: '/manufacturers', permission: 'inventory:manufacturers:read' },
    { key: 'nav.procedureTemplates', icon: 'pi-list-check', routerLink: '/procedure-templates', permission: 'inventory:procedure-templates:read' },

    { key: 'nav.requisitions', icon: 'pi-file-edit', routerLink: '/requisitions', permission: 'inventory:requisitions:read', groupKey: 'navGroup.procurement' },
    { key: 'nav.rfqs', icon: 'pi-send', routerLink: '/rfqs', permission: 'inventory:rfqs:read' },
    { key: 'nav.supplierContracts', icon: 'pi-file-edit', routerLink: '/supplier-contracts', permission: 'inventory:contracts:read' },
    { key: 'nav.purchaseOrders', icon: 'pi-shopping-cart', routerLink: '/purchase-orders', permission: 'inventory:purchase-orders:read' },
    { key: 'nav.asns', icon: 'pi-truck', routerLink: '/asns', permission: 'inventory:asn:read' },
    { key: 'nav.invoiceMatching', icon: 'pi-file-check', routerLink: '/invoice-matching', permission: 'inventory:invoice-matching:read' },

    { key: 'nav.goodsReceipts', icon: 'pi-inbox', routerLink: '/goods-receipts', permission: 'inventory:goods-receipts:read', groupKey: 'navGroup.receivingQuality' },
    { key: 'nav.qualityInspections', icon: 'pi-verified', routerLink: '/quality-inspections', permission: 'inventory:inspect:read' },
    { key: 'nav.quarantine', icon: 'pi-ban', routerLink: '/quarantine', permission: 'inventory:inspect:read' },
    { key: 'nav.supplierReturns', icon: 'pi-replay', routerLink: '/supplier-returns', permission: 'inventory:supplier-returns:read' },

    { key: 'nav.issues', icon: 'pi-arrow-up-right', routerLink: '/issues', permission: 'inventory:issues:read', groupKey: 'navGroup.stockMovement' },
    { key: 'nav.departmentRequisitions', icon: 'pi-file-import', routerLink: '/department-requisitions', permission: 'inventory:department-requisitions:read' },
    { key: 'nav.picking', icon: 'pi-shopping-bag', routerLink: '/pick-lists', permission: 'inventory:picking:read' },
    { key: 'nav.pickingPolicies', icon: 'pi-sort-amount-down', routerLink: '/picking-policies', permission: 'inventory:picking-policies:read' },
    { key: 'nav.stockTransfers', icon: 'pi-truck', routerLink: '/stock-transfers', permission: 'inventory:transfers:read' },
    { key: 'nav.warehouseTransfers', icon: 'pi-arrow-right-arrow-left', routerLink: '/warehouse-transfers', permission: 'inventory:transfers:read' },
    { key: 'nav.reservations', icon: 'pi-bookmark', routerLink: '/reservations', permission: 'inventory:reservations:read' },

    { key: 'nav.cycleCounts', icon: 'pi-list-check', routerLink: '/cycle-counts', permission: 'inventory:cycle-counts:read', groupKey: 'navGroup.stockControl' },
    { key: 'nav.adjustments', icon: 'pi-sliders-h', routerLink: '/adjustments', permission: 'inventory:adjustments:read' },
    { key: 'nav.returns', icon: 'pi-undo', routerLink: '/returns', permission: 'inventory:returns:read' },
    { key: 'nav.disposals', icon: 'pi-trash', routerLink: '/disposals', permission: 'inventory:disposals:read' },
    { key: 'nav.recalls', icon: 'pi-megaphone', routerLink: '/recalls', permission: 'inventory:recalls:read' },
    { key: 'nav.consignment', icon: 'pi-handshake', routerLink: '/consignment', permission: 'inventory:consignment:read' },
    { key: 'nav.replenishment', icon: 'pi-chart-line', routerLink: '/replenishment', permission: 'inventory:parlevels:read' },

    { key: 'nav.warehouseShortages', icon: 'pi-exclamation-triangle', routerLink: '/warehouse-shortages', permission: 'inventory:reports:read', groupKey: 'navGroup.monitoring' },
    { key: 'nav.expiringStock', icon: 'pi-calendar-times', routerLink: '/expiring-stock', permission: 'inventory:reports:read' },
    { key: 'nav.coldChain', icon: 'pi-sun', routerLink: '/cold-chain', permission: 'inventory:coldchain:read' },
    { key: 'nav.stockValuation', icon: 'pi-wallet', routerLink: '/stock-valuation', permission: 'inventory:cost:view' },
    { key: 'nav.specReports', icon: 'pi-chart-bar', routerLink: '/spec-reports', permission: 'inventory:reports:read' },
    { key: 'nav.ledger', icon: 'pi-book', routerLink: '/ledger', permission: 'inventory:ledger:read' },

    { key: 'nav.analytics', icon: 'pi-chart-line', routerLink: '/analytics', permission: 'inventory:analytics:read', groupKey: 'navGroup.analysis' },
    { key: 'nav.classification', icon: 'pi-sort-amount-down', routerLink: '/classification', permission: 'inventory:classification:read' },
    { key: 'nav.consumptionReport', icon: 'pi-user', routerLink: '/consumption-report', permission: 'inventory:patient-consumption:read' },
    { key: 'nav.traceExplorer', icon: 'pi-sitemap', routerLink: '/trace', permission: 'inventory:stock-lots:read' },
    { key: 'nav.activityLog', icon: 'pi-history', routerLink: '/audit-log', permission: 'audit:log:read' },
    { key: 'nav.integration', icon: 'pi-sync', routerLink: '/integration', permission: 'inventory:integration:read' },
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

    // Only the first entry of a section carries its groupKey, so the heading has to be carried
    // forward before filtering: drop the first entry of a section and the rest would silently fold
    // into the section above, which reads as a nav bug rather than a permission one.
    let section: string | undefined;
    const withSection = this.staticItems.map((item) => {
      section = item.groupKey ?? section;
      return { item, section };
    });

    const headed = new Set<string>();

    return withSection
      .filter(({ item }) => this.permissionService.hasPermission(item.permission))
      .map(({ item, section: groupKey }) => {
        // The heading lands on whichever entry survived first, and a section whose entries were all
        // filtered out never renders a heading at all.
        const group = groupKey !== undefined && !headed.has(groupKey)
          ? this.translate.instant(groupKey)
          : undefined;

        if (groupKey !== undefined) {
          headed.add(groupKey);
        }

        return {
          label: this.translate.instant(item.key),
          icon: item.icon,
          routerLink: item.routerLink,
          group,
          badge: this.badgeFor(item.routerLink),
        };
      });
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
