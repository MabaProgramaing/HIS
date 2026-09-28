import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiClient, AppShellLayoutComponent, SimpleChartComponent, SimpleChartDatum } from '@greenland/his-shared';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="fin-dash">
        <header class="fin-dash__header">
          <div>
            <h1>Financial Dashboard</h1>
            @if (dashboard(); as d) {
              <p class="fin-dash__subtitle">Year to date {{ d.from }} to {{ d.to }}, from the posted ledger. Select any figure to open its report.</p>
            }
          </div>
          <label class="fin-dash__asof">
            As of
            <input pInputText type="date" [ngModel]="asOf()" (ngModelChange)="setAsOf($event)" aria-label="As of date" />
          </label>
        </header>

        @if (dashboard(); as d) {
          <section class="fin-dash__kpis" aria-label="Headline figures">
            @for (tile of tiles(); track tile.label) {
              <a class="fin-dash__kpi" [routerLink]="tile.link" [queryParams]="tile.queryParams" [attr.title]="tile.hint">
                <span class="fin-dash__kpi-label">{{ tile.label }}</span>
                @if (tile.value === null) {
                  <span class="fin-dash__kpi-restricted"><i class="pi pi-lock" aria-hidden="true"></i> Restricted</span>
                } @else {
                  <span class="fin-dash__kpi-value" [class.fin-dash__kpi-value--negative]="tile.value < 0">{{ tile.value | number: '1.0-0' }}</span>
                }
              </a>
            }
          </section>

          <section class="fin-dash__grid" aria-label="Trends">
            @for (chart of charts(); track chart.label) {
              <p-card [header]="chart.label + ' (12 months)'">
                @if (chart.data === null) {
                  <p class="fin-dash__restricted-note"><i class="pi pi-lock" aria-hidden="true"></i> You are not granted this figure.</p>
                } @else {
                  <gl-simple-chart class="fin-dash__chart" [type]="chart.type" [data]="chart.data" [label]="chart.label" [ariaLabel]="chart.label + ' trend'" [color]="chart.color" />
                }
              </p-card>
            }
          </section>

          <section class="fin-dash__grid" aria-label="Financial health">
            <p-card header="Financial Health">
              <dl class="fin-dash__ratios">
                @for (ratio of ratios(); track ratio.label) {
                  <div class="fin-dash__ratio">
                    <dt><a [routerLink]="ratio.link">{{ ratio.label }}</a></dt>
                    <dd>{{ ratio.value === null ? '—' : (ratio.value | number: '1.0-2') + ratio.unit }}</dd>
                  </div>
                }
              </dl>
            </p-card>

            <p-card header="Budget vs Actual">
              @if (d.budget; as b) {
                <a class="fin-dash__budget" routerLink="/budgets">
                  <span>{{ b.code }} — {{ b.name }} ({{ b.version }})</span>
                  <span>Budgeted {{ b.budgeted | number: '1.0-0' }}</span>
                  <span>Actual {{ b.actual | number: '1.0-0' }}</span>
                  <p-tag [severity]="b.variance >= 0 ? 'success' : 'danger'" [value]="'Variance ' + (b.variance | number: '1.0-0')" />
                </a>
              } @else {
                <p class="fin-dash__restricted-note">No budget for this fiscal year yet.</p>
              }
            </p-card>
          </section>

          <section class="fin-dash__grid" aria-label="Aging">
            @for (aging of agings(); track aging.label) {
              <p-card [header]="aging.label">
                <p-table [value]="[aging.buckets]" styleClass="billing-table">
                  <ng-template #header>
                    <tr>
                      <th class="fin-dash__num">Current</th>
                      <th class="fin-dash__num">1-30</th>
                      <th class="fin-dash__num">31-60</th>
                      <th class="fin-dash__num">61-90</th>
                      <th class="fin-dash__num">90+</th>
                      <th class="fin-dash__num">Total</th>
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

          <section class="fin-dash__grid" aria-label="Top parties">
            @for (list of parties(); track list.label) {
              <p-card [header]="list.label">
                @if (list.rows.length === 0) {
                  <p class="fin-dash__restricted-note">Nothing invoiced in this period.</p>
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

            <p-card header="Top Products">
              @if (d.topProducts.length === 0) {
                <p class="fin-dash__restricted-note">No item lines invoiced in this period.</p>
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

          <section class="fin-dash__grid" aria-label="Revenue by dimension">
            @for (cut of dimensionCuts(); track cut.label) {
              <p-card [header]="cut.label">
                @if (cut.rows.length === 0) {
                  <p class="fin-dash__restricted-note">No revenue posted this period.</p>
                } @else {
                  <p-table [value]="cut.rows" styleClass="billing-table">
                    <ng-template #body let-row>
                      <tr>
                        <td>{{ row.code ? row.code + ' — ' + row.name : '(unassigned)' }}</td>
                        <td class="fin-dash__num">{{ row.revenue | number: '1.0-0' }}</td>
                      </tr>
                    </ng-template>
                  </p-table>
                }
              </p-card>
            }
          </section>

          @if (d.inventoryKpis; as kpis) {
            <section class="fin-dash__grid" aria-label="Inventory KPIs">
              <p-card header="Inventory KPIs">
                <p-table [value]="kpis" styleClass="billing-table">
                  <ng-template #body let-kpi>
                    <tr>
                      <td>{{ kpi.key }}</td>
                      <td class="fin-dash__num">
                        @if (kpi.value === null) {
                          —
                        } @else {
                          {{ kpi.value | number: '1.0-2' }}{{ kpi.unit }}
                        }
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-card>
            </section>
          }
        } @else {
          <p class="fin-dash__subtitle">Loading…</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './financial-dashboard.page.scss',
})
export class FinancialDashboardPage {
  private readonly api = inject(ApiClient);

  protected readonly asOf = signal(new Date().toISOString().slice(0, 10));
  protected readonly dashboard = signal<FinancialDashboard | null>(null);

  protected readonly tiles = computed<Tile[]>(() => {
    const d = this.dashboard();

    if (!d) {
      return [];
    }

    const k = d.kpis;
    return [
      { label: 'Revenue', value: k.revenue, link: '/income-statement', hint: 'Revenue accounts, year to date' },
      { label: 'Expenses', value: k.expenses, link: '/income-statement', hint: 'Expense accounts, year to date' },
      { label: 'Cost of Sales', value: k.costOfSales, link: '/trial-balance', hint: 'Accounts inventory costs issued stock to' },
      { label: 'Gross Profit', value: k.grossProfit, link: '/income-statement', hint: 'Revenue less cost of sales' },
      { label: 'Net Profit', value: k.netProfit, link: '/income-statement', hint: 'Revenue less expenses' },
      { label: 'Receivables', value: k.receivables, link: '/ar-aging', hint: 'Open customer invoice balances' },
      { label: 'Payables', value: k.payables, link: '/ap-aging', hint: 'Open supplier invoice balances' },
      { label: 'Cash', value: k.cash, link: '/cash-forecast', hint: 'Cash and bank account balances' },
    ];
  });

  protected readonly charts = computed<TrendChart[]>(() => {
    const d = this.dashboard();

    if (!d) {
      return [];
    }

    const series = (pick: (p: FinancialDashboard['trend'][number]) => number | null): SimpleChartDatum[] | null =>
      d.trend.some((p) => pick(p) === null) ? null : d.trend.map((p) => ({ label: p.month.slice(0, 7), value: pick(p) ?? 0 }));

    return [
      { label: 'Revenue', color: '#2563eb', type: 'bar', data: series((p) => p.revenue) },
      { label: 'Expenses', color: '#dc2626', type: 'bar', data: series((p) => p.expenses) },
      { label: 'Gross Profit', color: '#16a34a', type: 'line', data: series((p) => p.grossProfit) },
      { label: 'Net Profit', color: '#0d9488', type: 'line', data: series((p) => p.netProfit) },
      { label: 'Net Cash Flow', color: '#7c3aed', type: 'bar', data: series((p) => p.netCashFlow) },
    ];
  });

  protected readonly ratios = computed(() => {
    const h = this.dashboard()?.health;

    if (!h) {
      return [];
    }

    return [
      { label: 'Current ratio', value: h.currentRatio, unit: '', link: '/balance-sheet' },
      { label: 'Quick ratio', value: h.quickRatio, unit: '', link: '/balance-sheet' },
      { label: 'Working capital', value: h.workingCapital, unit: '', link: '/balance-sheet' },
      { label: 'Gross margin', value: h.grossMarginPercent, unit: '%', link: '/income-statement' },
      { label: 'Net margin', value: h.netMarginPercent, unit: '%', link: '/income-statement' },
      { label: 'Days sales outstanding', value: h.daysSalesOutstanding, unit: ' d', link: '/ar-aging' },
      { label: 'Days payable outstanding', value: h.daysPayableOutstanding, unit: ' d', link: '/ap-aging' },
      { label: 'Overdue receivables', value: h.overdueReceivablePercent, unit: '%', link: '/ar-aging' },
      { label: 'Overdue payables', value: h.overduePayablePercent, unit: '%', link: '/ap-aging' },
    ];
  });

  protected readonly agings = computed(() => {
    const d = this.dashboard();
    return d
      ? [
          { label: 'AR Aging', buckets: d.arAging, link: '/ar-aging' },
          { label: 'AP Aging', buckets: d.apAging, link: '/ap-aging' },
        ]
      : [];
  });

  protected readonly parties = computed(() => {
    const d = this.dashboard();
    return d
      ? [
          { label: 'Top Customers', rows: d.topCustomers, link: '/sales-invoices', query: (row: DashboardParty) => ({ customerId: row.id }) },
          { label: 'Top Suppliers', rows: d.topSuppliers, link: '/purchase-invoices', query: (row: DashboardParty) => ({ supplierId: row.id }) },
        ]
      : [];
  });

  protected readonly dimensionCuts = computed(() => {
    const d = this.dashboard();
    return d
      ? [
          { label: 'Revenue by Branch', rows: d.revenueByBranch },
          { label: 'Revenue by Department', rows: d.revenueByDepartment },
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
