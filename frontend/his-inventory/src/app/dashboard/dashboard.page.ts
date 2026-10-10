import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AuthService,
  HeatmapCell,
  HeatmapComponent,
  PermissionService,
  SimpleChartComponent,
  SimpleChartDatum,
  SkeletonComponent,
  StatTileComponent,
  ThemeService,
  WorkQueueListComponent,
  WorkQueueRow,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { NavBadgeService } from '../shared/nav-badge.service';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { toWorkQueueRows } from './dashboard-work-queues';
import { DashboardService } from './dashboard.service';
import {
  ConsumptionTrendReport,
  CoverHeatmap,
  DashboardAlert,
  DashboardOverview,
  DashboardTile,
  StockMovementByWarehouseReport,
  TopConsumedItemsReport,
} from './dashboard.models';
import { HeatmapView, TILE_PRESENTATION, orderTiles, toAppRoute, toHeatmapView } from './dashboard-overview';

/**
 * Resolves the brand tokens to concrete colours for chart.js. Falls back to the document's own
 * computed text colour if a variable is missing, so a chart never renders colourless and this file
 * never names a colour of its own (HIS-070: every colour comes from tokens.scss).
 */
function readChartColors(): { primary: string; success: string; inbound: string; outbound: string } {
  const styles = getComputedStyle(document.documentElement);
  const read = (name: string) => styles.getPropertyValue(name).trim() || styles.color;

  return {
    primary: read('--gl-color-primary'),
    success: read('--gl-color-success-fg'),
    inbound: read('--gl-color-info-fg'),
    outbound: read('--gl-color-warning-fg'),
  };
}

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/**
 * A single landing page for any authenticated user with inventory-module access -- not a
 * per-role/persona dashboard (no separate "Warehouse Keeper" variant), matching the Phase 10 plan's
 * explicit sizing note that a full role-scoped dashboard system would be over-scoping. Gated only by
 * the existing route-level `module:inventory` permission guard, same as every other page here.
 *
 * HIS-061 rebuilt the top of the page around one question -- "what needs me today": seven
 * gl-stat-tiles from GetDashboardOverviewQuery (three grouped reads, one request), each opening the
 * filtered list behind its number; a warehouse × category heatmap of days of cover from
 * GetCoverHeatmapQuery (the HIS-052 figure, grouped); and the caller's last inventory alerts
 * (HIS-041) with their deep links. The counts used to be one page of each list endpoint, which
 * undercounted past a page and cost five requests; they are real aggregates now, and facility
 * context (HIS-031) applies to all of them because the queries are facility-scoped.
 *
 * Phase 21 adds three real chart widgets backed by Phase 20's dedicated dashboard analytics
 * endpoints (GetTopConsumedItemsQuery / GetConsumptionTrendQuery / GetStockMovementByWarehouseQuery),
 * replacing that phase's items-per-category proof-of-concept chart.
 *
 * This comment used to describe a "Quick Actions" tile row as well. There is no such row -- it was
 * removed at some point and the paragraph, along with its whole `dashboard.actions.*` i18n block,
 * was left behind describing a section nobody could see. Both are gone now.
 *
 * What replaces it is a **work list**: the queues from NavCounts that have something in them and
 * that this caller may open, between the tiles and the panels. The distinction worth keeping is the
 * one the tiles already make -- a tile answers "how are we doing" and is always there whatever its
 * value, a work row answers "what do I do next" and only earns a line when it is non-zero. Four of
 * the ten counts are deliberately left off; see dashboard-work-queues.ts for which and why.
 */
@Component({
  selector: 'his-inventory-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    RouterLink,
    InventoryPageComponent,
    ButtonModule,
    SimpleChartComponent,
    SkeletonComponent,
    StatTileComponent,
    WorkQueueListComponent,
    HeatmapComponent,
    TranslatePipe,
  ],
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

        @if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'dashboard.loadErrorTitle' | translate }}</p>
            <p class="inventory-empty__subtitle">{{ loadError() }}</p>
            <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="load()" />
          </div>
        }

        <!-- What needs me today: every tile is the way into the filtered list behind its number, and
             a tile shows a skeleton rather than a zero until its count has arrived. -->
        <section class="dashboard__tiles" aria-labelledby="dashboard-tiles-title">
          <div class="dashboard__tiles-head">
            <h2 class="inventory-section-title" id="dashboard-tiles-title">{{ 'dashboard.triage.needsAttention' | translate }}</h2>
            <a class="dashboard__wizard-link" routerLink="/procurement/wizard"><i class="pi pi-compass" aria-hidden="true"></i> {{ 'dashboard.startProcurement' | translate }}</a>
          </div>
          <div class="dashboard__tile-grid">
            @for (tile of tiles(); track tile.key) {
              <gl-stat-tile
                [label]="tileLabel(tile) | translate: { days: expiringWithinDays() }"
                [count]="tile.count"
                [icon]="tilePresentation(tile).icon"
                [tone]="tilePresentation(tile).tone"
                [route]="tileRoute(tile)"
                [queryParams]="tile.queryParams"
              />
            }
          </div>
          @if (allClear()) {
            <p class="dashboard__all-clear">
              <i class="pi pi-check-circle" aria-hidden="true"></i>
              <span>
                <strong>{{ 'dashboard.triage.allClear' | translate }}</strong>
                <span class="dashboard__all-clear-hint">{{ 'dashboard.triage.allClearHint' | translate }}</span>
              </span>
            </p>
          }
        </section>

        <!-- What is actually waiting for this user. Only queues with something in them, and only
             the ones whose list they may open -- so this section disappears for somebody whose job
             none of it is, rather than showing them six zeroes. -->
        @if (workQueues().length > 0) {
          <section class="dashboard__work" aria-labelledby="dashboard-work-title">
            <h2 class="inventory-section-title" id="dashboard-work-title">{{ 'dashboard.work.title' | translate }}</h2>
            <gl-work-queue-list [rows]="workQueues()" [ariaLabel]="'dashboard.work.title' | translate" />
          </section>
        }

        <div class="dashboard__two-up">
          <!-- Days of cover per warehouse and category: the HIS-052 figure folded so a site can see
               which shelf runs out first without opening the replenishment page. -->
          <section class="dashboard__panel" aria-labelledby="dashboard-heatmap-title">
            <h2 class="inventory-section-title" id="dashboard-heatmap-title">{{ 'dashboard.heatmap.title' | translate }}</h2>
            <p class="dashboard__chart-caption">{{ 'dashboard.heatmap.caption' | translate: { days: heatmapWindowDays() } }}</p>
            @if (heatmapLoading()) {
              <gl-skeleton height="8rem" />
            } @else if (heatmapView(); as view) {
              @if (view.rows.length && view.columns.length) {
                <gl-heatmap
                  [rows]="view.rows"
                  [columns]="view.columns"
                  [cells]="view.cells"
                  [cornerLabel]="'dashboard.heatmap.corner' | translate"
                  [ariaLabel]="'dashboard.heatmap.title' | translate"
                  [emptyText]="'dashboard.heatmap.noConsumption' | translate"
                  (cellSelected)="openCoverCell($event)"
                />
                <p class="dashboard__legend" aria-hidden="true">
                  <span class="dashboard__legend-item dashboard__legend-item--danger">{{ 'dashboard.heatmap.short' | translate }}</span>
                  <span class="dashboard__legend-item dashboard__legend-item--warning">{{ 'dashboard.heatmap.tight' | translate }}</span>
                  <span class="dashboard__legend-item dashboard__legend-item--success">{{ 'dashboard.heatmap.covered' | translate }}</span>
                  <span class="dashboard__legend-item dashboard__legend-item--neutral">{{ 'dashboard.heatmap.unknown' | translate }}</span>
                </p>
              } @else {
                <div class="inventory-empty inventory-empty--compact">
                  <span class="inventory-empty__icon"><i class="pi pi-th-large" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'dashboard.heatmap.empty' | translate }}</p>
                </div>
              }
            }
          </section>

          <!-- The last inventory alerts addressed to this person (HIS-041), newest first, each a way
               to the screen the alert is about. -->
          <section class="dashboard__panel" aria-labelledby="dashboard-alerts-title">
            <h2 class="inventory-section-title" id="dashboard-alerts-title">{{ 'dashboard.alerts.title' | translate }}</h2>
            @if (loading()) {
              <gl-skeleton height="8rem" />
            } @else if (alerts().length) {
              <ul class="dashboard__alert-feed">
                @for (alert of alerts(); track alert.id) {
                  <li class="dashboard__alert-item" [class.dashboard__alert-item--unread]="!alert.readAt">
                    @if (alertRoute(alert); as route) {
                      <a class="dashboard__alert-link" [routerLink]="route">{{ alert.title }}</a>
                    } @else if (alert.deepLink) {
                      <a class="dashboard__alert-link" [href]="alert.deepLink">{{ alert.title }}</a>
                    } @else {
                      <span class="dashboard__alert-link">{{ alert.title }}</span>
                    }
                    <span class="dashboard__alert-body">{{ alert.body }}</span>
                    <time class="dashboard__alert-time" [attr.datetime]="alert.createdAt">{{ alert.createdAt | date: 'medium' }}</time>
                  </li>
                }
              </ul>
              <a class="dashboard__alert-rules" routerLink="/alert-rules">{{ 'dashboard.alerts.manageRules' | translate }}</a>
            } @else {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-bell" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.alerts.empty' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.alerts.emptyHint' | translate }}</p>
              </div>
            }
          </section>
        </div>

        <h2 class="inventory-section-title">{{ 'dashboard.analytics' | translate }}</h2>

        <div class="dashboard__charts-grid">
          <div class="dashboard__chart-card">
            <h2 class="dashboard__chart-title">{{ 'dashboard.charts.topConsumedItems' | translate }}</h2>
            @if (topConsumedItemsCount() > 0) {
              <p class="dashboard__chart-caption">
                {{ 'dashboard.charts.topConsumedItemsCaption' | translate: { top: topConsumedItemsCount(), months: topConsumedItemsMonths() } }}
              </p>
            }
            <div class="dashboard__chart-slot">
            @if (!topConsumedItemsLoading() && topConsumedItemsData().length > 0) {
              <div class="dashboard__chart-canvas-wrap">
                <gl-simple-chart
                  type="bar"
                  [data]="topConsumedItemsData()"
                  [label]="'dashboard.charts.quantityIssued' | translate"
                  [ariaLabel]="'dashboard.charts.topConsumedItemsAriaLabel' | translate: { months: topConsumedItemsMonths() }"
                  [color]="chartColors().primary"
                />
              </div>
            } @else if (!topConsumedItemsLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-chart-bar" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.charts.noConsumptionYet' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.charts.noConsumptionInWindow' | translate: { months: topConsumedItemsMonths() } }}</p>
              </div>
            }
            </div>
          </div>

          <div class="dashboard__chart-card">
            <h2 class="dashboard__chart-title">{{ 'dashboard.charts.consumptionTrend' | translate }}</h2>
            @if (consumptionTrendMonths(); as months) {
              <p class="dashboard__chart-caption">{{ 'dashboard.charts.consumptionTrendCaption' | translate: { months } }}</p>
            }
            <div class="dashboard__chart-slot">
            @if (!consumptionTrendLoading() && consumptionTrendData().length > 0) {
              <div class="dashboard__chart-canvas-wrap">
                <gl-simple-chart
                  type="line"
                  [data]="consumptionTrendData()"
                  [label]="'dashboard.charts.quantityIssued' | translate"
                  [ariaLabel]="'dashboard.charts.consumptionTrendAriaLabel' | translate: { months: consumptionTrendMonths() }"
                  [color]="chartColors().success"
                />
              </div>
            } @else if (!consumptionTrendLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.charts.noConsumptionYet' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.charts.noTrendInWindow' | translate: { months: consumptionTrendMonths() } }}</p>
              </div>
            }
            </div>
          </div>

          <div class="dashboard__chart-card dashboard__chart-card--wide">
            <h2 class="dashboard__chart-title">{{ 'dashboard.charts.stockMovementByWarehouse' | translate }}</h2>
            @if (stockMovementMonths(); as months) {
              <p class="dashboard__chart-caption">{{ 'dashboard.charts.stockMovementCaption' | translate: { months } }}</p>
            }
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
                      [color]="chartColors().inbound"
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
                      [color]="chartColors().outbound"
                    />
                  </div>
                </div>
              </div>
            } @else if (!stockMovementLoading()) {
              <div class="inventory-empty inventory-empty--compact">
                <span class="inventory-empty__icon"><i class="pi pi-warehouse" aria-hidden="true"></i></span>
                <p class="inventory-empty__title">{{ 'dashboard.charts.noStockMovementYet' | translate }}</p>
                <p class="inventory-empty__subtitle">{{ 'dashboard.charts.noStockMovementDetail' | translate: { months: stockMovementMonths() } }}</p>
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
  private readonly router = inject(Router);
  private readonly dashboardService = inject(DashboardService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly navBadges = inject(NavBadgeService);

  private readonly themeService = inject(ThemeService);

  /**
   * Chart.js paints onto a canvas, so it needs resolved colours -- it cannot read a CSS variable.
   * These are read from the computed styles rather than hardcoded, and re-read when the theme
   * flips (the root effect that writes data-theme runs before this view is checked), so the charts
   * follow the theme instead of sitting outside it as four unrelated hex values did before.
   */
  protected readonly chartColors = computed(() => {
    this.themeService.theme();
    return readChartColors();
  });

  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly overview = signal<DashboardOverview | null>(null);
  protected readonly heatmapLoading = signal(true);
  protected readonly heatmap = signal<CoverHeatmap | null>(null);

  /**
   * The work list. Reads the counts the sidebar is already polling -- one endpoint a minute for the
   * whole app -- so this costs a signal read rather than a request, and  is called
   * here too so the list still fills if the nav is not mounted beside it.
   */
  protected readonly workQueues = computed<WorkQueueRow[]>(() =>
    toWorkQueueRows(
      this.navBadges.counts(),
      (key) => this.translate.instant(key),
      (code) => this.permissionService.hasPermission(code),
    ),
  );

  protected readonly tiles = computed<DashboardTile[]>(() => orderTiles(this.overview()?.tiles ?? []));
  protected readonly alerts = computed<DashboardAlert[]>(() => this.overview()?.alerts ?? []);
  protected readonly expiringWithinDays = computed(() => this.overview()?.expiringWithinDays ?? 30);
  protected readonly heatmapWindowDays = computed(() => this.heatmap()?.windowDays ?? 30);
  /** Everything loaded and every tile at zero: the calm state, said out loud rather than left as a row of zeros. */
  protected readonly allClear = computed(() => {
    const overview = this.overview();
    return !!overview && !this.loadError() && overview.tiles.every((t) => t.count === 0);
  });

  protected readonly heatmapView = computed<HeatmapView | null>(() => {
    const heatmap = this.heatmap();
    if (!heatmap) {
      return null;
    }
    const arabic = this.translate.currentLang() === 'ar';
    return toHeatmapView(
      heatmap,
      (code, name, arabicName) => `${code} — ${arabic && arabicName ? arabicName : name}`,
      this.translate.instant('dashboard.heatmap.dayUnit'),
    );
  });

  protected readonly topConsumedItemsLoading = signal(true);
  protected readonly consumptionTrendLoading = signal(true);
  protected readonly stockMovementLoading = signal(true);
  protected readonly topConsumedItems = signal<TopConsumedItemsReport | null>(null);
  protected readonly consumptionTrend = signal<ConsumptionTrendReport | null>(null);
  protected readonly stockMovement = signal<StockMovementByWarehouseReport | null>(null);

  /**
   * What the three chart captions say, taken from the response rather than written into a sentence
   * (HIS-194).
   *
   * Each report carries the `monthsBack` the handler actually used -- after its own clamp, so a request
   * for 48 months reports the 3 it was reduced to. The captions used to state 10, 3 and 12 as literals in
   * two locale files, which made them right only while nobody passed a different window; the clamp made
   * that failure intermittent rather than constant, since an out-of-range request lands back on the
   * number the caption happened to name.
   *
   * `topConsumedItemsCount` is the rows on screen, not the requested top: the server reports the window
   * but not the limit, and "Top 7 items" is true of a chart with seven bars whatever was asked for.
   */
  protected readonly topConsumedItemsMonths = computed<number | null>(() => this.topConsumedItems()?.monthsBack ?? null);
  protected readonly topConsumedItemsCount = computed(() => this.topConsumedItems()?.items.length ?? 0);
  protected readonly consumptionTrendMonths = computed<number | null>(() => this.consumptionTrend()?.monthsBack ?? null);
  protected readonly stockMovementMonths = computed<number | null>(() => this.stockMovement()?.monthsBack ?? null);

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

    // Idempotent, and the sidebar normally calls it first -- but the work list must not depend on
    // the nav being mounted beside it to have numbers.
    this.navBadges.ensurePolling();
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.heatmapLoading.set(true);

    this.dashboardService.getOverview().subscribe({
      next: (overview) => {
        this.overview.set(overview);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('dashboard.partialDataError'));
        this.loading.set(false);
      },
    });

    this.dashboardService.getCoverHeatmap().subscribe({
      next: (heatmap) => {
        this.heatmap.set(heatmap);
        this.heatmapLoading.set(false);
      },
      error: () => this.heatmapLoading.set(false),
    });
  }

  protected tilePresentation(tile: DashboardTile) {
    return TILE_PRESENTATION[tile.key];
  }

  protected tileLabel(tile: DashboardTile): string {
    return TILE_PRESENTATION[tile.key].labelKey;
  }

  protected tileRoute(tile: DashboardTile): string | null {
    return toAppRoute(tile.route);
  }

  protected alertRoute(alert: DashboardAlert): string | null {
    return alert.deepLink ? toAppRoute(alert.deepLink) : null;
  }

  /** A heatmap cell opens the replenishment page for that warehouse: the list behind the colour. */
  protected openCoverCell(cell: HeatmapCell): void {
    void this.router.navigate(['/replenishment'], { queryParams: { warehouseId: cell.rowId, categoryId: cell.columnId } });
  }

  protected loadCharts(): void {
    this.topConsumedItemsLoading.set(true);
    this.consumptionTrendLoading.set(true);
    this.stockMovementLoading.set(true);

    // No window arguments: the handler's own defaults are the only ones, and the response says which
    // window it used (HIS-194).
    this.dashboardService.getTopConsumedItems().subscribe({
      next: (report) => {
        this.topConsumedItems.set(report);
        this.topConsumedItemsLoading.set(false);
      },
      error: () => this.topConsumedItemsLoading.set(false),
    });

    this.dashboardService.getConsumptionTrend().subscribe({
      next: (report) => {
        this.consumptionTrend.set(report);
        this.consumptionTrendLoading.set(false);
      },
      error: () => this.consumptionTrendLoading.set(false),
    });

    this.dashboardService.getStockMovementByWarehouse().subscribe({
      next: (report) => {
        this.stockMovement.set(report);
        this.stockMovementLoading.set(false);
      },
      error: () => this.stockMovementLoading.set(false),
    });
  }
}
