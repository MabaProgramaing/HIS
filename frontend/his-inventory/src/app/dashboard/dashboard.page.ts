import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {AuthService, SimpleChartComponent, SimpleChartDatum, SkeletonComponent} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ItemService } from '../items/item.service';
import { LedgerService } from '../ledger/ledger.service';
import { CycleCountService } from '../cycle-counts/cycle-count.service';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { DashboardService } from './dashboard.service';
import { ConsumptionTrendReport, StockMovementByWarehouseReport, TopConsumedItemsReport } from './dashboard.models';

/**
 * Resolves the brand tokens to concrete colours for chart.js. Falls back to the token's own value
 * if the variable is missing, so a chart never renders colourless.
 */
function readChartColors(): { primary: string; success: string; inbound: string; outbound: string } {
  const styles = getComputedStyle(document.documentElement);
  const read = (name: string, fallback: string) => styles.getPropertyValue(name).trim() || fallback;

  return {
    primary: read('--gl-color-primary', '#0f766e'),
    success: read('--gl-color-success-fg', '#15803d'),
    inbound: read('--gl-color-info-fg', '#1e40af'),
    outbound: read('--gl-color-warning-fg', '#b45309'),
  };
}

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
  imports: [RouterLink, InventoryPageComponent, ButtonModule, SimpleChartComponent, SkeletonComponent, TranslatePipe],
  template: `
    <his-inventory-page bare>
      <div class="dashboard">
        <header class="dashboard__header">
          <div>
            <h1>{{ 'dashboard.title' | translate }}</h1>
            <p class="dashboard__subtitle">
              @if (username(); as username) {
                {{ 'dashboard.welcomeBackNamed' | translate }} {{ username }}.
              } @else {
                {{ 'dashboard.welcomeBack' | translate }}
              }
            </p>
          </div>
        </header>

        <!-- The first thing a shift sees. One row per alert so a critical shortage and a
             90-day expiry warning do not look alike, and each row is a way into the filtered
             list rather than a notice to acknowledge. -->
        @if (!loading()) {
          <section class="dashboard__triage" aria-labelledby="dashboard-triage-title">
            <h2 class="inventory-section-title" id="dashboard-triage-title">
              {{ 'dashboard.triage.needsAttention' | translate }}
            </h2>

            @if (shortageCount() > 0) {
              <a class="dashboard__alert dashboard__alert--danger" [routerLink]="['/warehouse-shortages']">
                <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>
                <span class="dashboard__alert-text">
                  {{ shortageCount() }} {{ 'dashboard.banner.itemsAtOrBelowReorder' | translate }}
                </span>
                <span class="dashboard__alert-cue">{{ 'dashboard.triage.review' | translate }}</span>
              </a>
            }

            @if (expiringStockCount() > 0) {
              <a class="dashboard__alert dashboard__alert--warning" [routerLink]="['/expiring-stock']">
                <i class="pi pi-clock" aria-hidden="true"></i>
                <span class="dashboard__alert-text">
                  {{ expiringStockCount() }} {{ 'dashboard.banner.lotsExpiring90Days' | translate }}
                </span>
                <span class="dashboard__alert-cue">{{ 'dashboard.triage.review' | translate }}</span>
              </a>
            }

            @if (posAwaitingApprovalCount() > 0) {
              <a class="dashboard__alert dashboard__alert--info" [routerLink]="['/purchase-orders']">
                <i class="pi pi-shopping-cart" aria-hidden="true"></i>
                <span class="dashboard__alert-text">
                  {{ posAwaitingApprovalCount() }} {{ 'dashboard.kpi.posAwaitingApproval' | translate }}
                </span>
                <span class="dashboard__alert-cue">{{ 'dashboard.triage.review' | translate }}</span>
              </a>
            }

            @if (shortageCount() === 0 && expiringStockCount() === 0 && posAwaitingApprovalCount() === 0) {
              <p class="dashboard__all-clear">
                <i class="pi pi-check-circle" aria-hidden="true"></i>
                <span>
                  <strong>{{ 'dashboard.triage.allClear' | translate }}</strong>
                  <span class="dashboard__all-clear-hint">{{ 'dashboard.triage.allClearHint' | translate }}</span>
                </span>
              </p>
            }
          </section>
        }

        @if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'dashboard.loadErrorTitle' | translate }}</p>
            <p class="inventory-empty__subtitle">{{ loadError() }}</p>
            <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="load()" />
          </div>
        }

        <div class="inventory-kpi-grid">
          <a class="inventory-kpi-card inventory-kpi-card--link" routerLink="/items"><span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              {{ 'dashboard.kpi.activeItems' | translate }}
            </span>
            <span class="inventory-kpi-card__value">@if (loading()) {<gl-skeleton width="3.5rem" height="2rem" />} @else {{{ activeItemCount() }}}</span></a>
          <a class="inventory-kpi-card inventory-kpi-card--danger inventory-kpi-card--link" routerLink="/warehouse-shortages"><span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
              {{ 'dashboard.kpi.openShortages' | translate }}
            </span>
            <span class="inventory-kpi-card__value">@if (loading()) {<gl-skeleton width="3.5rem" height="2rem" />} @else {{{ shortageCount() }}}</span></a>
          <a class="inventory-kpi-card inventory-kpi-card--warning inventory-kpi-card--link" routerLink="/cycle-counts"><span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
              {{ 'dashboard.kpi.pendingCycleCounts' | translate }}
            </span>
            <span class="inventory-kpi-card__value">@if (loading()) {<gl-skeleton width="3.5rem" height="2rem" />} @else {{{ pendingCycleCountCount() }}}</span></a>
          <a class="inventory-kpi-card inventory-kpi-card--link" routerLink="/purchase-orders"><span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-shopping-cart" aria-hidden="true"></i></span>
              {{ 'dashboard.kpi.posAwaitingApproval' | translate }}
            </span>
            <span class="inventory-kpi-card__value">@if (loading()) {<gl-skeleton width="3.5rem" height="2rem" />} @else {{{ posAwaitingApprovalCount() }}}</span></a>
        </div>

        <h2 class="inventory-section-title">{{ 'dashboard.analytics' | translate }}</h2>

        <div class="dashboard__charts-grid">
          <div class="dashboard__chart-card">
            <h2 class="dashboard__chart-title">{{ 'dashboard.charts.topConsumedItems' | translate }}</h2>
            <p class="dashboard__chart-caption">{{ 'dashboard.charts.topConsumedItemsCaption' | translate }}</p>
            <div class="dashboard__chart-slot">
            @if (!topConsumedItemsLoading() && topConsumedItemsData().length > 0) {
              <div class="dashboard__chart-canvas-wrap">
                <gl-simple-chart
                  type="bar"
                  [data]="topConsumedItemsData()"
                  [label]="'dashboard.charts.quantityIssued' | translate"
                  [ariaLabel]="'dashboard.charts.topConsumedItemsAriaLabel' | translate"
                  [color]="chartColors.primary"
                />
              </div>
            } @else if (!topConsumedItemsLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-chart-bar" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.charts.noConsumptionYet' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.charts.noConsumption3Months' | translate }}</p>
              </div>
            }
            </div>
          </div>

          <div class="dashboard__chart-card">
            <h2 class="dashboard__chart-title">{{ 'dashboard.charts.consumptionTrend' | translate }}</h2>
            <p class="dashboard__chart-caption">{{ 'dashboard.charts.consumptionTrendCaption' | translate }}</p>
            <div class="dashboard__chart-slot">
            @if (!consumptionTrendLoading() && consumptionTrendData().length > 0) {
              <div class="dashboard__chart-canvas-wrap">
                <gl-simple-chart
                  type="line"
                  [data]="consumptionTrendData()"
                  [label]="'dashboard.charts.quantityIssued' | translate"
                  [ariaLabel]="'dashboard.charts.consumptionTrendAriaLabel' | translate"
                  [color]="chartColors.success"
                />
              </div>
            } @else if (!consumptionTrendLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.charts.noConsumptionYet' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.charts.noConsumption12Months' | translate }}</p>
              </div>
            }
            </div>
          </div>

          <div class="dashboard__chart-card dashboard__chart-card--wide">
            <h2 class="dashboard__chart-title">{{ 'dashboard.charts.stockMovementByWarehouse' | translate }}</h2>
            <p class="dashboard__chart-caption">{{ 'dashboard.charts.stockMovementCaption' | translate }}</p>
            <div class="dashboard__chart-slot dashboard__chart-slot--split">
            @if (!stockMovementLoading() && stockMovementInboundData().length > 0) {
              <div class="dashboard__chart-split">
                <div>
                  <p class="dashboard__chart-subcaption">{{ 'dashboard.charts.inbound' | translate }}</p>
                  <div class="dashboard__chart-canvas-wrap dashboard__chart-canvas-wrap--split">
                    <gl-simple-chart
                      type="bar"
                      [data]="stockMovementInboundData()"
                      [label]="'dashboard.charts.inboundQuantity' | translate"
                      [ariaLabel]="'dashboard.charts.inboundAriaLabel' | translate"
                      [color]="chartColors.inbound"
                    />
                  </div>
                </div>
                <div>
                  <p class="dashboard__chart-subcaption">{{ 'dashboard.charts.outbound' | translate }}</p>
                  <div class="dashboard__chart-canvas-wrap dashboard__chart-canvas-wrap--split">
                    <gl-simple-chart
                      type="bar"
                      [data]="stockMovementOutboundData()"
                      [label]="'dashboard.charts.outboundQuantity' | translate"
                      [ariaLabel]="'dashboard.charts.outboundAriaLabel' | translate"
                      [color]="chartColors.outbound"
                    />
                  </div>
                </div>
              </div>
            } @else if (!stockMovementLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-warehouse" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.charts.noStockMovementYet' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.charts.noStockMovementDetail' | translate }}</p>
              </div>
            }
            </div>
          </div>
        </div>

      </div>
    </his-inventory-page>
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
  private readonly translate = inject(TranslateService);

  /**
   * Chart.js paints onto a canvas, so it needs resolved colours -- it cannot read a CSS variable.
   * These are read from the computed styles once rather than hardcoded, so the charts follow the
   * theme instead of sitting outside it as four unrelated hex values did before.
   */
  protected readonly chartColors = readChartColors();

  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly activeItemCount = signal(0);
  protected readonly shortageCount = signal(0);
  protected readonly expiringStockCount = signal(0);
  protected readonly pendingCycleCountCount = signal(0);
  protected readonly posAwaitingApprovalCount = signal(0);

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

    let failures = 0;
    const finish = () => {
      this.loading.set(false);
      if (failures > 0) {
        this.loadError.set(this.translate.instant('dashboard.partialDataError'));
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
