import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { BillingNavComponent } from '../shared/billing-nav.component';

/** One row of the profitability analysis (spec §76). A null id is postings carrying no value for the dimension. */
export interface ProfitabilityLine {
  id: string | null;
  code: string | null;
  name: string | null;
  revenue: number;
  costOfSales: number | null;
  grossProfit: number | null;
  grossMarginPercent: number | null;
  otherExpenses: number;
  netProfit: number | null;
}

const DIMENSIONS = [
  { value: 'Branch', label: 'Branch' },
  { value: 'Department', label: 'Department' },
  { value: 'Project', label: 'Project' },
  { value: 'CostCenter', label: 'Cost Center' },
  { value: 'ProfitCenter', label: 'Profit Center' },
  { value: 'BusinessUnit', label: 'Business Unit' },
  { value: 'SalesChannel', label: 'Sales Channel' },
];

function isoDate(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'his-billing-profitability-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, CardModule, SelectModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="prof-page">
        <header class="prof-page__header">
          <div>
            <h1>Profitability</h1>
            <p class="prof-page__subtitle">Revenue, cost of sales, gross and net profit of posted activity, cut by one ledger dimension (spec §76). Figures come from the posted journal, so they agree with the financial statements. Customer, product, supplier and salesperson cuts are not available here yet.</p>
          </div>
        </header>

        <p-card>
          <div class="prof-page__row">
            <label class="prof-page__field">
              Dimension
              <p-select [options]="dimensions" optionLabel="label" optionValue="value" [ngModel]="dimension()" (ngModelChange)="onDimensionChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="prof-page__field">
              From
              <input type="date" [ngModel]="from()" (ngModelChange)="onRangeChange('from', $event)" [ngModelOptions]="{ standalone: true }" aria-label="From date" />
            </label>
            <label class="prof-page__field">
              To
              <input type="date" [ngModel]="to()" (ngModelChange)="onRangeChange('to', $event)" [ngModelOptions]="{ standalone: true }" aria-label="To date" />
            </label>
          </div>
        </p-card>

        @if (error(); as message) {
          <p-card>
            <p class="prof-page__error">{{ message }}</p>
          </p-card>
        } @else if (loading() && rows() === null) {
          <p-card>
            <p class="prof-page__subtitle">Loading...</p>
          </p-card>
        } @else if (rows(); as lines) {
          <p-card>
            @if (lines.length === 0) {
              <div class="prof-page__empty">
                <p class="billing-empty__title">No posted activity in this range</p>
                <p class="billing-empty__subtitle">Nothing was posted against this dimension between these dates.</p>
              </div>
            } @else {
              <table class="prof-page__table">
                <thead>
                  <tr>
                    <th>{{ dimensionLabel() }}</th>
                    <th class="prof-page__amount">Revenue</th>
                    <th class="prof-page__amount">Cost of Sales</th>
                    <th class="prof-page__amount">Gross Profit</th>
                    <th class="prof-page__amount">Margin %</th>
                    <th class="prof-page__amount">Other Expenses</th>
                    <th class="prof-page__amount">Net Profit</th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of lines; track line.id ?? 'unassigned') {
                    <tr>
                      <td>
                        @if (line.id === null) {
                          <em>Unassigned</em>
                        } @else {
                          <span class="prof-page__code">{{ line.code }}</span> {{ line.name }}
                        }
                      </td>
                      <td class="prof-page__amount">{{ line.revenue | number: '1.2-2' }}</td>
                      <td class="prof-page__amount">{{ restricted(line.costOfSales) }}</td>
                      <td class="prof-page__amount">{{ restricted(line.grossProfit) }}</td>
                      <td class="prof-page__amount">{{ line.grossMarginPercent === null ? 'Restricted' : (line.grossMarginPercent | number: '1.1-1') + '%' }}</td>
                      <td class="prof-page__amount">{{ line.otherExpenses | number: '1.2-2' }}</td>
                      <td class="prof-page__amount">{{ restricted(line.netProfit) }}</td>
                    </tr>
                  }
                  <tr class="prof-page__totals-row">
                    <td>Total</td>
                    <td class="prof-page__amount">{{ totals().revenue | number: '1.2-2' }}</td>
                    <td class="prof-page__amount">{{ totals().costOfSales === null ? 'Restricted' : (totals().costOfSales | number: '1.2-2') }}</td>
                    <td class="prof-page__amount">{{ totals().grossProfit === null ? 'Restricted' : (totals().grossProfit | number: '1.2-2') }}</td>
                    <td class="prof-page__amount">{{ totals().marginPercent === null ? 'Restricted' : (totals().marginPercent | number: '1.1-1') + '%' }}</td>
                    <td class="prof-page__amount">{{ totals().otherExpenses | number: '1.2-2' }}</td>
                    <td class="prof-page__amount">{{ totals().netProfit === null ? 'Restricted' : (totals().netProfit | number: '1.2-2') }}</td>
                  </tr>
                </tbody>
              </table>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './profitability.page.scss',
})
export class ProfitabilityPage {
  private readonly api = inject(ApiClient);

  protected readonly dimensions = DIMENSIONS;
  protected readonly dimension = signal('Branch');
  protected readonly from = signal(isoDate(new Date(new Date().getFullYear(), 0, 1)));
  protected readonly to = signal(isoDate(new Date()));
  protected readonly rows = signal<ProfitabilityLine[] | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly dimensionLabel = computed(() => DIMENSIONS.find((d) => d.value === this.dimension())?.label ?? '');

  /** Totals across every row. A figure the viewer may not see (null on any row) is withheld from the total too. */
  protected readonly totals = computed(() => {
    const lines = this.rows() ?? [];
    const sum = (pick: (l: ProfitabilityLine) => number | null): number | null => {
      const values = lines.map(pick);
      return values.some((v) => v === null) ? null : values.reduce<number>((total, v) => total + (v ?? 0), 0);
    };

    const revenue = lines.reduce((total, l) => total + l.revenue, 0);
    const costOfSales = sum((l) => l.costOfSales);
    const grossProfit = sum((l) => l.grossProfit);

    return {
      revenue,
      costOfSales,
      grossProfit,
      marginPercent: grossProfit === null || revenue === 0 ? null : Math.round((grossProfit / revenue) * 1000) / 10,
      otherExpenses: lines.reduce((total, l) => total + l.otherExpenses, 0),
      netProfit: sum((l) => l.netProfit),
    };
  });

  constructor() {
    this.load();
  }

  protected onDimensionChange(value: string): void {
    this.dimension.set(value);
    this.load();
  }

  protected onRangeChange(which: 'from' | 'to', value: string): void {
    if (which === 'from') {
      this.from.set(value);
    } else {
      this.to.set(value);
    }

    if (this.from() && this.to()) {
      this.load();
    }
  }

  protected restricted(value: number | null): string {
    return value === null ? 'Restricted' : new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value);
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.api
      .get<ProfitabilityLine[]>('/billing/profitability', { dimension: this.dimension(), from: this.from(), to: this.to() })
      .subscribe({
        next: (lines) => {
          this.rows.set(lines);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Could not load profitability for this range. Check that the From date is on or before the To date.');
          this.loading.set(false);
        },
      });
  }
}
