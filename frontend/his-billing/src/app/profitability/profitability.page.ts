import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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

const DIMENSIONS = ['Branch', 'Department', 'Project', 'CostCenter', 'ProfitCenter', 'BusinessUnit', 'SalesChannel'];

function isoDate(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'his-billing-profitability-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, CardModule, SelectModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="prof-page">
        <header class="prof-page__header">
          <div>
            <h1>{{ 'profitability.title' | translate }}</h1>
            <p class="prof-page__subtitle">{{ 'profitability.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card>
          <div class="prof-page__row">
            <label class="prof-page__field">
              {{ 'profitability.dimension' | translate }}
              <p-select [options]="dimensions()" optionLabel="label" optionValue="value" [ngModel]="dimension()" (ngModelChange)="onDimensionChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="prof-page__field">
              {{ 'profitability.from' | translate }}
              <input type="date" [ngModel]="from()" (ngModelChange)="onRangeChange('from', $event)" [ngModelOptions]="{ standalone: true }" [attr.aria-label]="'profitability.fromDate' | translate" />
            </label>
            <label class="prof-page__field">
              {{ 'profitability.to' | translate }}
              <input type="date" [ngModel]="to()" (ngModelChange)="onRangeChange('to', $event)" [ngModelOptions]="{ standalone: true }" [attr.aria-label]="'profitability.toDate' | translate" />
            </label>
          </div>
        </p-card>

        @if (error(); as message) {
          <p-card>
            <p class="prof-page__error">{{ message }}</p>
          </p-card>
        } @else if (loading() && rows() === null) {
          <p-card>
            <p class="prof-page__subtitle">{{ 'profitability.loading' | translate }}</p>
          </p-card>
        } @else if (rows(); as lines) {
          <p-card>
            @if (lines.length === 0) {
              <div class="prof-page__empty">
                <p class="billing-empty__title">{{ 'profitability.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'profitability.emptySubtitle' | translate }}</p>
              </div>
            } @else {
              <table class="prof-page__table">
                <thead>
                  <tr>
                    <th>{{ dimensionLabel() }}</th>
                    <th class="prof-page__amount">{{ 'profitability.revenue' | translate }}</th>
                    <th class="prof-page__amount">{{ 'profitability.costOfSales' | translate }}</th>
                    <th class="prof-page__amount">{{ 'profitability.grossProfit' | translate }}</th>
                    <th class="prof-page__amount">{{ 'profitability.marginPercent' | translate }}</th>
                    <th class="prof-page__amount">{{ 'profitability.otherExpenses' | translate }}</th>
                    <th class="prof-page__amount">{{ 'profitability.netProfit' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of lines; track line.id ?? 'unassigned') {
                    <tr>
                      <td>
                        @if (line.id === null) {
                          <em>{{ 'profitability.unassigned' | translate }}</em>
                        } @else {
                          <span class="prof-page__code">{{ line.code }}</span> {{ line.name }}
                        }
                      </td>
                      <td class="prof-page__amount">{{ line.revenue | number: '1.2-2' }}</td>
                      <td class="prof-page__amount">{{ restricted(line.costOfSales) }}</td>
                      <td class="prof-page__amount">{{ restricted(line.grossProfit) }}</td>
                      <td class="prof-page__amount">{{ line.grossMarginPercent === null ? ('profitability.restricted' | translate) : (line.grossMarginPercent | number: '1.1-1') + '%' }}</td>
                      <td class="prof-page__amount">{{ line.otherExpenses | number: '1.2-2' }}</td>
                      <td class="prof-page__amount">{{ restricted(line.netProfit) }}</td>
                    </tr>
                  }
                  <tr class="prof-page__totals-row">
                    <td>{{ 'common.total' | translate }}</td>
                    <td class="prof-page__amount">{{ totals().revenue | number: '1.2-2' }}</td>
                    <td class="prof-page__amount">{{ totals().costOfSales === null ? ('profitability.restricted' | translate) : (totals().costOfSales | number: '1.2-2') }}</td>
                    <td class="prof-page__amount">{{ totals().grossProfit === null ? ('profitability.restricted' | translate) : (totals().grossProfit | number: '1.2-2') }}</td>
                    <td class="prof-page__amount">{{ totals().marginPercent === null ? ('profitability.restricted' | translate) : (totals().marginPercent | number: '1.1-1') + '%' }}</td>
                    <td class="prof-page__amount">{{ totals().otherExpenses | number: '1.2-2' }}</td>
                    <td class="prof-page__amount">{{ totals().netProfit === null ? ('profitability.restricted' | translate) : (totals().netProfit | number: '1.2-2') }}</td>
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
  private readonly translate = inject(TranslateService);

  protected readonly dimensions = computed(() => {
    this.translate.currentLang();
    return DIMENSIONS.map((value) => ({ value, label: this.translate.instant(`profitability.dimensions.${value}`) }));
  });
  protected readonly dimension = signal('Branch');
  protected readonly from = signal(isoDate(new Date(new Date().getFullYear(), 0, 1)));
  protected readonly to = signal(isoDate(new Date()));
  protected readonly rows = signal<ProfitabilityLine[] | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly dimensionLabel = computed(() => this.dimensions().find((d) => d.value === this.dimension())?.label ?? '');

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
    return value === null
      ? this.translate.instant('profitability.restricted')
      : new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value);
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
          this.error.set(this.translate.instant('profitability.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
