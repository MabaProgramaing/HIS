import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService, AppShellLayoutComponent, SimpleChartComponent, SimpleChartDatum } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemService } from '../items/item.service';
import { LedgerService } from '../ledger/ledger.service';
import { CycleCountService } from '../cycle-counts/cycle-count.service';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { DashboardService } from './dashboard.service';
import { ConsumptionTrendReport, StockMovementByWarehouseReport, TopConsumedItemsReport } from './dashboard.models';

interface ActionTile {
  label: string;
  description: string;
  icon: string;
  routerLink: string;
}

interface QuickLink {
  label: string;
  description: string;
  icon: string;
  routerLink: string;
}

const QUICK_ACTIONS: ActionTile[] = [
  { label: 'Post an Issue', description: 'Record stock issued out to consumption.', icon: 'pi-upload', routerLink: '/issues/new' },
  {
    label: 'Receive Goods',
    description: 'Receive against an approved purchase order.',
    icon: 'pi-inbox',
    routerLink: '/purchase-orders',
  },
  {
    label: 'Start a Cycle Count',
    description: 'Plan a new physical stock count.',
    icon: 'pi-list-check',
    routerLink: '/cycle-counts/new',
  },
  {
    label: 'Create a Transfer',
    description: 'Move stock between warehouses.',
    icon: 'pi-arrow-right-arrow-left',
    routerLink: '/warehouse-transfers/new',
  },
];

const QUICK_LINKS: QuickLink[] = [
  { label: 'Items', description: 'Manage the item master.', icon: 'pi-box', routerLink: '/items' },
  {
    label: 'Purchase Orders',
    description: 'Review and track supplier orders.',
    icon: 'pi-shopping-cart',
    routerLink: '/purchase-orders',
  },
  {
    label: 'Warehouse Shortages',
    description: 'Items at or below reorder point.',
    icon: 'pi-exclamation-triangle',
    routerLink: '/warehouse-shortages',
  },
  {
    label: 'Cycle Counts',
    description: 'Review planned and in-progress counts.',
    icon: 'pi-clipboard',
    routerLink: '/cycle-counts',
  },
  { label: 'Stock Overview', description: 'Balances across every item and warehouse.', icon: 'pi-chart-bar', routerLink: '/stock-overview' },
  { label: 'Ledger', description: 'Browse posted and reversed inventory transactions.', icon: 'pi-book', routerLink: '/ledger' },
];

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/**
 * A single landing page for any authenticated user with inventory-module access -- not a
 * per-role/persona dashboard (no separate "Warehouse Keeper" variant), matching the Phase 10 plan's
 * explicit sizing note that a full role-scoped dashboard system would be over-scoping. Gated only by
 * the existing route-level `module:inventory` permission guard, same as every other page here.
 *
 * KPI tiles are non-financial counts only (no cost/value figures) per the plan. Each tile is computed
 * from one page of its underlying cursor-paginated list endpoint (pageSize capped high enough to be
 * accurate at current data volumes) -- there is no dedicated aggregate-count endpoint for any of these
 * resources, the same documented limitation already called out for the Purchase Orders KPI bar in
 * doc.md's Known Gaps. If the catalog grows past a single page, these undercount until a real
 * aggregate endpoint is built.
 *
 * Phase 21 adds three real chart widgets backed by Phase 20's dedicated dashboard analytics
 * endpoints (GetTopConsumedItemsQuery / GetConsumptionTrendQuery / GetStockMovementByWarehouseQuery),
 * replacing that phase's items-per-category proof-of-concept chart, plus a "Quick Actions" tile row
 * that is visually distinct from the "Reports & Views" navigation links below it -- actions start a
 * workflow (e.g. Post an Issue lands on a blank form ready to submit), links merely open a list/report.
 * "Receive Goods" routes to /purchase-orders because goods receipts in this app are always created by
 * receiving against a specific approved PO (see purchase-order-detail.page.ts's inline "Receive Goods"
 * card) -- there is no standalone goods-receipt creation route to link to directly.
 */
@Component({
  selector: 'his-inventory-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, RouterLink, InventoryNavComponent, ButtonModule, SimpleChartComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="dashboard">
        <header class="dashboard__header">
          <div>
            <h1>Inventory Overview</h1>
            <p class="dashboard__subtitle">
              @if (username(); as username) {
                Welcome back, {{ username }}.
              } @else {
                Welcome back.
              }
            </p>
          </div>
        </header>

        @if (!loading() && !bannerDismissed() && (shortageCount() > 0 || expiringStockCount() > 0)) {
          <div
            role="alert"
            style="display: flex; gap: 0.75rem; padding: 1rem; border-radius: 8px; background: #fef3c7; color: #92400e"
          >
            <i class="pi pi-bell" aria-hidden="true"></i>
            <div style="flex: 1; min-width: 0">
              @if (shortageCount() > 0) {
                <p style="margin: 0">
                  <a style="color: inherit" [routerLink]="['/warehouse-shortages']">{{ shortageCount() }} item{{ shortageCount() === 1 ? '' : 's' }}
                  at or below reorder point</a>
                </p>
              }
              @if (expiringStockCount() > 0) {
                <p style="margin: 0">
                  <a style="color: inherit" [routerLink]="['/expiring-stock']">{{ expiringStockCount() }} lot{{ expiringStockCount() === 1 ? '' : 's' }}
                  expiring within 90 days</a>
                </p>
              }
            </div>
            <p-button
              severity="secondary"
              [text]="true"
              icon="pi pi-times"
              ariaLabel="Dismiss"
              (onClick)="bannerDismissed.set(true)"
            />
          </div>
        }

        @if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">Some dashboard data couldn't be loaded</p>
            <p class="inventory-empty__subtitle">{{ loadError() }}</p>
            <p-button severity="secondary" [outlined]="true" label="Retry" (onClick)="load()" />
          </div>
        }

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              Active Items
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : activeItemCount() }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
              Open Shortages
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : shortageCount() }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
              Pending Cycle Counts
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : pendingCycleCountCount() }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-shopping-cart" aria-hidden="true"></i></span>
              POs Awaiting Approval
            </span>
            <span class="inventory-kpi-card__value">{{ loading() ? '—' : posAwaitingApprovalCount() }}</span>
          </div>
        </div>

        <div class="dashboard__section-title">Quick Actions</div>

        <div class="dashboard__actions-grid">
          @for (action of quickActions; track action.routerLink) {
            <a class="dashboard__action-tile" [routerLink]="action.routerLink">
              <span class="dashboard__action-icon"><i [class]="'pi ' + action.icon" aria-hidden="true"></i></span>
              <span class="dashboard__action-label">{{ action.label }}</span>
              <span class="dashboard__action-description">{{ action.description }}</span>
              <span class="dashboard__action-arrow"><i class="pi pi-arrow-right" aria-hidden="true"></i></span>
            </a>
          }
        </div>

        <div class="dashboard__section-title">Analytics</div>

        <div class="dashboard__charts-grid">
          <div class="dashboard__chart-card">
            <h2 class="dashboard__chart-title">Top Consumed Items</h2>
            <p class="dashboard__chart-caption">Top 10 items by quantity issued, last 3 months.</p>
            @if (!topConsumedItemsLoading() && topConsumedItemsData().length > 0) {
              <div class="dashboard__chart-canvas-wrap">
                <gl-simple-chart
                  type="bar"
                  [data]="topConsumedItemsData()"
                  label="Quantity Issued"
                  ariaLabel="Top consumed items over the last 3 months"
                  color="#3b82f6"
                />
              </div>
            } @else if (!topConsumedItemsLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-chart-bar" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">No consumption yet</p>
                <p class="inventory-empty__subtitle">No issue transactions were posted in the last 3 months.</p>
              </div>
            }
          </div>

          <div class="dashboard__chart-card">
            <h2 class="dashboard__chart-title">Consumption Trend</h2>
            <p class="dashboard__chart-caption">Total quantity issued per month, last 12 months.</p>
            @if (!consumptionTrendLoading() && consumptionTrendData().length > 0) {
              <div class="dashboard__chart-canvas-wrap">
                <gl-simple-chart
                  type="line"
                  [data]="consumptionTrendData()"
                  label="Quantity Issued"
                  ariaLabel="Consumption trend over the last 12 months"
                  color="#059669"
                />
              </div>
            } @else if (!consumptionTrendLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">No consumption yet</p>
                <p class="inventory-empty__subtitle">No issue transactions were posted in the last 12 months.</p>
              </div>
            }
          </div>

          <div class="dashboard__chart-card dashboard__chart-card--wide">
            <h2 class="dashboard__chart-title">Stock Movement by Warehouse</h2>
            <p class="dashboard__chart-caption">Total inbound and outbound quantity per warehouse, last 3 months.</p>
            @if (!stockMovementLoading() && stockMovementInboundData().length > 0) {
              <div class="dashboard__chart-split">
                <div>
                  <p class="dashboard__chart-subcaption">Inbound</p>
                  <div class="dashboard__chart-canvas-wrap dashboard__chart-canvas-wrap--split">
                    <gl-simple-chart
                      type="bar"
                      [data]="stockMovementInboundData()"
                      label="Inbound Quantity"
                      ariaLabel="Inbound stock movement per warehouse"
                      color="#0ea5e9"
                    />
                  </div>
                </div>
                <div>
                  <p class="dashboard__chart-subcaption">Outbound</p>
                  <div class="dashboard__chart-canvas-wrap dashboard__chart-canvas-wrap--split">
                    <gl-simple-chart
                      type="bar"
                      [data]="stockMovementOutboundData()"
                      label="Outbound Quantity"
                      ariaLabel="Outbound stock movement per warehouse"
                      color="#f97316"
                    />
                  </div>
                </div>
              </div>
            } @else if (!stockMovementLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-warehouse" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">No stock movement yet</p>
                <p class="inventory-empty__subtitle">No inbound or outbound transactions were posted in the last 3 months.</p>
              </div>
            }
          </div>
        </div>

        <div class="dashboard__section-title">Reports &amp; Views</div>

        <div class="dashboard__links-grid">
          @for (link of quickLinks; track link.routerLink) {
            <a class="dashboard__link-card" [routerLink]="link.routerLink">
              <span class="dashboard__link-icon"><i [class]="'pi ' + link.icon" aria-hidden="true"></i></span>
              <span class="dashboard__link-label">{{ link.label }}</span>
              <span class="dashboard__link-description">{{ link.description }}</span>
            </a>
          }
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './dashboard.page.scss',
})
export class DashboardPage {
  private readonly authService = inject(AuthService);
  private readonly itemService = inject(ItemService);
  private readonly ledgerService = inject(LedgerService);
  private readonly cycleCountService = inject(CycleCountService);
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly dashboardService = inject(DashboardService);

  protected readonly quickActions = QUICK_ACTIONS;
  protected readonly quickLinks = QUICK_LINKS;

  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly activeItemCount = signal(0);
  protected readonly shortageCount = signal(0);
  protected readonly expiringStockCount = signal(0);
  protected readonly pendingCycleCountCount = signal(0);
  protected readonly posAwaitingApprovalCount = signal(0);
  protected readonly bannerDismissed = signal(false);

  protected readonly topConsumedItemsLoading = signal(true);
  protected readonly consumptionTrendLoading = signal(true);
  protected readonly stockMovementLoading = signal(true);
  protected readonly topConsumedItems = signal<TopConsumedItemsReport | null>(null);
  protected readonly consumptionTrend = signal<ConsumptionTrendReport | null>(null);
  protected readonly stockMovement = signal<StockMovementByWarehouseReport | null>(null);

  protected readonly topConsumedItemsData = computed<SimpleChartDatum[]>(() =>
    (this.topConsumedItems()?.items ?? []).map((item) => ({
      label: item.itemCode,
      value: item.totalQuantityIssued,
    })),
  );

  protected readonly consumptionTrendData = computed<SimpleChartDatum[]>(() =>
    (this.consumptionTrend()?.monthlyTrend ?? []).map((entry) => ({
      label: `${MONTH_NAMES[entry.month - 1] ?? entry.month} ${entry.year}`,
      value: entry.totalIssuedQuantity,
    })),
  );

  protected readonly stockMovementInboundData = computed<SimpleChartDatum[]>(() =>
    (this.stockMovement()?.warehouses ?? []).map((warehouse) => ({
      label: warehouse.warehouseCode,
      value: warehouse.totalInboundQuantity,
    })),
  );

  protected readonly stockMovementOutboundData = computed<SimpleChartDatum[]>(() =>
    (this.stockMovement()?.warehouses ?? []).map((warehouse) => ({
      label: warehouse.warehouseCode,
      value: warehouse.totalOutboundQuantity,
    })),
  );

  protected readonly username = signal<string | null>(this.authService.currentUser()?.username ?? null);

  constructor() {
    this.load();
    this.loadCharts();
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.bannerDismissed.set(false);

    let failures = 0;
    const finish = () => {
      this.loading.set(false);
      if (failures > 0) {
        this.loadError.set('One or more KPI tiles may be showing stale or partial data.');
      }
    };

    let remaining = 5;
    const done = () => {
      remaining -= 1;
      if (remaining === 0) {
        finish();
      }
    };

    this.itemService.list(null, null, 200).subscribe({
      next: (page) => {
        this.activeItemCount.set(page.items.filter((item) => item.isActive).length);
        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.ledgerService.getWarehouseShortages(null, null).subscribe({
      next: (report) => {
        this.shortageCount.set(report.summary.totalRows);
        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.ledgerService.getExpiringStock(null, 90, null).subscribe({
      next: (report) => {
        this.expiringStockCount.set(report.totalRows);
        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.cycleCountService.list(null, 'Planned', null, null).subscribe({
      next: (planned) => {
        this.cycleCountService.list(null, 'InProgress', null, null).subscribe({
          next: (inProgress) => {
            this.pendingCycleCountCount.set(planned.items.length + inProgress.items.length);
            done();
          },
          error: () => {
            failures += 1;
            done();
          },
        });
      },
      error: () => {
        failures += 1;
        done();
      },
    });

    this.purchaseOrderService.list('Submitted', null).subscribe({
      next: (page) => {
        this.posAwaitingApprovalCount.set(page.items.length);
        done();
      },
      error: () => {
        failures += 1;
        done();
      },
    });
  }

  protected loadCharts(): void {
    this.topConsumedItemsLoading.set(true);
    this.consumptionTrendLoading.set(true);
    this.stockMovementLoading.set(true);

    this.dashboardService.getTopConsumedItems(10, 3).subscribe({
      next: (report) => {
        this.topConsumedItems.set(report);
        this.topConsumedItemsLoading.set(false);
      },
      error: () => this.topConsumedItemsLoading.set(false),
    });

    this.dashboardService.getConsumptionTrend(12).subscribe({
      next: (report) => {
        this.consumptionTrend.set(report);
        this.consumptionTrendLoading.set(false);
      },
      error: () => this.consumptionTrendLoading.set(false),
    });

    this.dashboardService.getStockMovementByWarehouse(3).subscribe({
      next: (report) => {
        this.stockMovement.set(report);
        this.stockMovementLoading.set(false);
      },
      error: () => this.stockMovementLoading.set(false),
    });
  }
}
