import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiClient, AppShellLayoutComponent, SimpleChartComponent, SimpleChartDatum, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';

interface AgingBuckets {
  current: number;
  days1To30: number;
  days31To60: number;
  days61To90: number;
  over90: number;
  total: number;
}

interface DimensionCut {
  id: string | null;
  code: string | null;
  name: string | null;
  revenue: number;
}

interface InventoryKpi {
  key: string;
  value: number | null;
  unit: string;
  numerator: number | null;
  denominator: number | null;
  higherIsBetter: boolean;
}

interface DashboardParty {
  id: string;
  code: string;
  name: string;
  amount: number;
}

interface FinancialDashboard {
  from: string;
  to: string;
  visibility: { cost: boolean; margin: boolean; netProfit: boolean; bankBalance: boolean };
  kpis: {
    revenue: number;
    expenses: number;
    costOfSales: number | null;
    grossProfit: number | null;
    netProfit: number | null;
    receivables: number;
    payables: number;
    cash: number | null;
  };
  trend: { month: string; revenue: number; expenses: number; grossProfit: number | null; netProfit: number | null; netCashFlow: number | null }[];
  topCustomers: DashboardParty[];
  topSuppliers: DashboardParty[];
  arAging: AgingBuckets;
  apAging: AgingBuckets;
  budget: { budgetId: string; code: string; name: string; version: string; budgeted: number; actual: number; variance: number } | null;
  health: {
    currentRatio: number | null;
    quickRatio: number | null;
    grossMarginPercent: number | null;
    netMarginPercent: number | null;
    daysSalesOutstanding: number | null;
    daysPayableOutstanding: number | null;
    workingCapital: number | null;
    overdueReceivablePercent: number | null;
    overduePayablePercent: number | null;
  };
  topProducts: DashboardParty[];
  revenueByBranch: DimensionCut[];
  revenueByDepartment: DimensionCut[];
  /** Null when the viewer lacks Inventory's own inventory:analytics:read permission -- a separate module's grant. */
  inventoryKpis: InventoryKpi[] | null;
}

interface Tile {
  label: string;
  value: number | null;
  link: string;
  queryParams?: Record<string, string>;
  hint: string;
}

interface TrendChart {
  label: string;
  color: string;
  type: 'bar' | 'line';
  data: SimpleChartDatum[] | null;
}

/**
 * The CEO/CFO dashboard (spec §74-77, §201-203): year-to-date headline figures, twelve months of trend, top
 * customers and suppliers, aging and budget, and financial-health ratios -- every figure links to the report it
 * comes from (spec §75). Figures the viewer is not granted (cost, margin, net profit, cash) show as restricted.
 */
@Component({
  selector: 'his-billing-financial-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DecimalPipe,
    FormsModule,
    InputTextModule,
    RouterLink,
    SimpleChartComponent,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="fin-dash">
        <header class="fin-dash__header">
          <div>
            <h1>{{ 'dashboard.title' | translate }}</h1>
            @if (dashboard(); as d) {
              <p class="fin-dash__subtitle">{{ 'dashboard.subtitle' | translate: { from: d.from, to: d.to } }}</p>
            }
          </div>
          <label class="fin-dash__asof">
            {{ 'dashboard.asOf' | translate }}
            <input pInputText type="date" [ngModel]="asOf()" (ngModelChange)="setAsOf($event)" [attr.aria-label]="'dashboard.asOfDate' | translate" />
          </label>
        </header>

        @if (dashboard(); as d) {
          <section class="fin-dash__kpis" [attr.aria-label]="'dashboard.headlineFigures' | translate">
            @for (tile of tiles(); track tile.label) {
              <a class="fin-dash__kpi" [routerLink]="tile.link" [queryParams]="tile.queryParams" [attr.title]="tile.hint">
                <span class="fin-dash__kpi-label">{{ tile.label }}</span>
                @if (tile.value === null) {
                  <span class="fin-dash__kpi-restricted"><i class="pi pi-lock" aria-hidden="true"></i> {{ 'dashboard.restricted' | translate }}</span>
                } @else {
                  <span class="fin-dash__kpi-value" [class.fin-dash__kpi-value--negative]="tile.value < 0">{{ tile.value | number: '1.0-0' }}</span>
                }
              </a>
            }
          </section>

          <section class="fin-dash__grid" [attr.aria-label]="'dashboard.trends' | translate">
            @for (chart of charts(); track chart.label) {
              <p-card [header]="'dashboard.twelveMonths' | translate: { label: chart.label }">
                @if (chart.data === null) {
                  <p class="fin-dash__restricted-note"><i class="pi pi-lock" aria-hidden="true"></i> {{ 'dashboard.notGranted' | translate }}</p>
                } @else {
                  <gl-simple-chart class="fin-dash__chart" [type]="chart.type" [data]="chart.data" [label]="chart.label" [ariaLabel]="'dashboard.trendOf' | translate: { label: chart.label }" [color]="chart.color" />
                }
              </p-card>
            }
          </section>

          <section class="fin-dash__grid" [attr.aria-label]="'dashboard.financialHealth' | translate">
            <p-card [header]="'dashboard.financialHealth' | translate">
              <dl class="fin-dash__ratios">
                @for (ratio of ratios(); track ratio.label) {
                  <div class="fin-dash__ratio">
                    <dt><a [routerLink]="ratio.link">{{ ratio.label }}</a></dt>
                    <dd>{{ ratio.value === null ? '—' : (ratio.value | number: '1.0-2') + ratio.unit }}</dd>
                  </div>
                }
              </dl>
            </p-card>

            <p-card [header]="'dashboard.budgetVsActual' | translate">
              @if (d.budget; as b) {
                <a class="fin-dash__budget" routerLink="/budgets">
                  <span>{{ b.code }} — {{ b.name }} ({{ b.version }})</span>
                  <span>{{ 'dashboard.budgeted' | translate: { amount: (b.budgeted | number: '1.0-0') } }}</span>
                  <span>{{ 'dashboard.actual' | translate: { amount: (b.actual | number: '1.0-0') } }}</span>
                  <p-tag [severity]="b.variance >= 0 ? 'success' : 'danger'" [value]="'dashboard.variance' | translate: { amount: (b.variance | number: '1.0-0') }" />
                </a>
              } @else {
                <p class="fin-dash__restricted-note">{{ 'dashboard.noBudget' | translate }}</p>
              }
            </p-card>
          </section>

          <section class="fin-dash__grid" [attr.aria-label]="'dashboard.aging' | translate">
            @for (aging of agings(); track aging.label) {
              <p-card [header]="aging.label">
                <p-table [value]="[aging.buckets]" styleClass="billing-table">
                  <ng-template #header>
                    <tr>
                      <th class="fin-dash__num">{{ 'dashboard.current' | translate }}</th>
                      <th class="fin-dash__num">1-30</th>
                      <th class="fin-dash__num">31-60</th>
                      <th class="fin-dash__num">61-90</th>
                      <th class="fin-dash__num">90+</th>
                      <th class="fin-dash__num">{{ 'common.total' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-b>
                    <tr class="fin-dash__row" [routerLink]="aging.link">
                      <td class="fin-dash__num">{{ b.current | number: '1.0-0' }}</td>
                      <td class="fin-dash__num">{{ b.days1To30 | number: '1.0-0' }}</td>
                      <td class="fin-dash__num">{{ b.days31To60 | number: '1.0-0' }}</td>
                      <td class="fin-dash__num">{{ b.days61To90 | number: '1.0-0' }}</td>
                      <td class="fin-dash__num">{{ b.over90 | number: '1.0-0' }}</td>
                      <td class="fin-dash__num">{{ b.total | number: '1.0-0' }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-card>
            }
          </section>

          <section class="fin-dash__grid" [attr.aria-label]="'dashboard.topParties' | translate">
            @for (list of parties(); track list.label) {
              <p-card [header]="list.label">
                @if (list.rows.length === 0) {
                  <p class="fin-dash__restricted-note">{{ 'dashboard.nothingInvoiced' | translate }}</p>
                } @else {
                  <p-table [value]="list.rows" styleClass="billing-table">
                    <ng-template #body let-row>
                      <tr class="fin-dash__row" [routerLink]="list.link" [queryParams]="list.query(row)">
                        <td><span class="fin-dash__code">{{ row.code }}</span> {{ row.name }}</td>
                        <td class="fin-dash__num">{{ row.amount | number: '1.0-0' }}</td>
                      </tr>
                    </ng-template>
                  </p-table>
                }
              </p-card>
            }

            <p-card [header]="'dashboard.topProducts' | translate">
              @if (d.topProducts.length === 0) {
                <p class="fin-dash__restricted-note">{{ 'dashboard.noItemLines' | translate }}</p>
              } @else {
                <p-table [value]="d.topProducts" styleClass="billing-table">
                  <ng-template #body let-row>
                    <tr>
                      <td><span class="fin-dash__code">{{ row.code }}</span> {{ row.name }}</td>
                      <td class="fin-dash__num">{{ row.amount | number: '1.0-0' }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              }
            </p-card>
          </section>

          <section class="fin-dash__grid" [attr.aria-label]="'dashboard.revenueByDimension' | translate">
            @for (cut of dimensionCuts(); track cut.label) {
              <p-card [header]="cut.label">
                @if (cut.rows.length === 0) {
                  <p class="fin-dash__restricted-note">{{ 'dashboard.noRevenue' | translate }}</p>
                } @else {
                  <p-table [value]="cut.rows" styleClass="billing-table">
                    <ng-template #body let-row>
                      <tr>
                        <td>{{ row.code ? row.code + ' — ' + row.name : ('dashboard.unassigned' | translate) }}</td>
                        <td class="fin-dash__num">{{ row.revenue | number: '1.0-0' }}</td>
                      </tr>
                    </ng-template>
                  </p-table>
                }
              </p-card>
            }
          </section>

          @if (d.inventoryKpis; as kpis) {
            <section class="fin-dash__grid" [attr.aria-label]="'dashboard.inventoryKpis' | translate">
              <p-card [header]="'dashboard.inventoryKpis' | translate">
                <p-table [value]="kpis" styleClass="billing-table">
                  <ng-template #body let-kpi>
                    <tr>
                      <td>{{ ('dashboard.kpi.' + kpi.key) | translate }}</td>
                      <td class="fin-dash__num">
                        @if (kpi.value === null) {
                          —
                        } @else {
                          {{ kpi.value | number: '1.0-2' }}{{ kpi.unit === 'value' ? '' : (('dashboard.kpiUnit.' + kpi.unit) | translate) }}
                        }
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-card>
            </section>
          }
        } @else {
          <p class="fin-dash__subtitle">{{ 'common.loading' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './financial-dashboard.page.scss',
})
export class FinancialDashboardPage {
  private readonly api = inject(ApiClient);
  private readonly translate = inject(TranslateService);

  protected readonly asOf = signal(localDateKey());
  protected readonly dashboard = signal<FinancialDashboard | null>(null);

  protected readonly tiles = computed<Tile[]>(() => {
    this.translate.currentLang();
    const d = this.dashboard();

    if (!d) {
      return [];
    }

    const k = d.kpis;
    return [
      { label: this.translate.instant('dashboard.revenue'), value: k.revenue, link: '/income-statement', hint: this.translate.instant('dashboard.hint.revenue') },
      { label: this.translate.instant('dashboard.expenses'), value: k.expenses, link: '/income-statement', hint: this.translate.instant('dashboard.hint.expenses') },
      { label: this.translate.instant('dashboard.costOfSales'), value: k.costOfSales, link: '/trial-balance', hint: this.translate.instant('dashboard.hint.costOfSales') },
      { label: this.translate.instant('dashboard.grossProfit'), value: k.grossProfit, link: '/income-statement', hint: this.translate.instant('dashboard.hint.grossProfit') },
      { label: this.translate.instant('dashboard.netProfit'), value: k.netProfit, link: '/income-statement', hint: this.translate.instant('dashboard.hint.netProfit') },
      { label: this.translate.instant('dashboard.receivables'), value: k.receivables, link: '/ar-aging', hint: this.translate.instant('dashboard.hint.receivables') },
      { label: this.translate.instant('dashboard.payables'), value: k.payables, link: '/ap-aging', hint: this.translate.instant('dashboard.hint.payables') },
      { label: this.translate.instant('dashboard.cash'), value: k.cash, link: '/cash-forecast', hint: this.translate.instant('dashboard.hint.cash') },
    ];
  });

  protected readonly charts = computed<TrendChart[]>(() => {
    this.translate.currentLang();
    const d = this.dashboard();

    if (!d) {
      return [];
    }

    const series = (pick: (p: FinancialDashboard['trend'][number]) => number | null): SimpleChartDatum[] | null =>
      d.trend.some((p) => pick(p) === null) ? null : d.trend.map((p) => ({ label: p.month.slice(0, 7), value: pick(p) ?? 0 }));

    return [
      { label: this.translate.instant('dashboard.revenue'), color: '#2563eb', type: 'bar', data: series((p) => p.revenue) },
      { label: this.translate.instant('dashboard.expenses'), color: '#dc2626', type: 'bar', data: series((p) => p.expenses) },
      { label: this.translate.instant('dashboard.grossProfit'), color: '#16a34a', type: 'line', data: series((p) => p.grossProfit) },
      { label: this.translate.instant('dashboard.netProfit'), color: '#0d9488', type: 'line', data: series((p) => p.netProfit) },
      { label: this.translate.instant('dashboard.netCashFlow'), color: '#7c3aed', type: 'bar', data: series((p) => p.netCashFlow) },
    ];
  });

  protected readonly ratios = computed(() => {
    this.translate.currentLang();
    const h = this.dashboard()?.health;

    if (!h) {
      return [];
    }

    return [
      { label: this.translate.instant('dashboard.currentRatio'), value: h.currentRatio, unit: '', link: '/balance-sheet' },
      { label: this.translate.instant('dashboard.quickRatio'), value: h.quickRatio, unit: '', link: '/balance-sheet' },
      { label: this.translate.instant('dashboard.workingCapital'), value: h.workingCapital, unit: '', link: '/balance-sheet' },
      { label: this.translate.instant('dashboard.grossMargin'), value: h.grossMarginPercent, unit: '%', link: '/income-statement' },
      { label: this.translate.instant('dashboard.netMargin'), value: h.netMarginPercent, unit: '%', link: '/income-statement' },
      { label: this.translate.instant('dashboard.daysSalesOutstanding'), value: h.daysSalesOutstanding, unit: this.translate.instant('dashboard.daysUnit'), link: '/ar-aging' },
      { label: this.translate.instant('dashboard.daysPayableOutstanding'), value: h.daysPayableOutstanding, unit: this.translate.instant('dashboard.daysUnit'), link: '/ap-aging' },
      { label: this.translate.instant('dashboard.overdueReceivables'), value: h.overdueReceivablePercent, unit: '%', link: '/ar-aging' },
      { label: this.translate.instant('dashboard.overduePayables'), value: h.overduePayablePercent, unit: '%', link: '/ap-aging' },
    ];
  });

  protected readonly agings = computed(() => {
    this.translate.currentLang();
    const d = this.dashboard();
    return d
      ? [
          { label: this.translate.instant('dashboard.arAging'), buckets: d.arAging, link: '/ar-aging' },
          { label: this.translate.instant('dashboard.apAging'), buckets: d.apAging, link: '/ap-aging' },
        ]
      : [];
  });

  protected readonly parties = computed(() => {
    this.translate.currentLang();
    const d = this.dashboard();
    return d
      ? [
          { label: this.translate.instant('dashboard.topCustomers'), rows: d.topCustomers, link: '/sales-invoices', query: (row: DashboardParty) => ({ customerId: row.id }) },
          { label: this.translate.instant('dashboard.topSuppliers'), rows: d.topSuppliers, link: '/purchase-invoices', query: (row: DashboardParty) => ({ supplierId: row.id }) },
        ]
      : [];
  });

  protected readonly dimensionCuts = computed(() => {
    this.translate.currentLang();
    const d = this.dashboard();
    return d
      ? [
          { label: this.translate.instant('dashboard.revenueByBranch'), rows: d.revenueByBranch },
          { label: this.translate.instant('dashboard.revenueByDepartment'), rows: d.revenueByDepartment },
        ]
      : [];
  });

  constructor() {
    this.load();
  }

  protected setAsOf(value: string): void {
    if (value) {
      this.asOf.set(value);
      this.load();
    }
  }

  private load(): void {
    this.api.get<FinancialDashboard>('/billing/dashboard', { asOf: this.asOf() }).subscribe((d) => this.dashboard.set(d));
  }
}
