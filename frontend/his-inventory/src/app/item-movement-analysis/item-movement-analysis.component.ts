import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ItemMovementAnalysis, MonthlyMovement } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';

const MONTH_LABELS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/**
 * How one item has moved over the last few months: the rate it leaves, how long the stock on hand
 * lasts at that rate, and which warehouses the movement happened in.
 *
 * This is the body of the standalone analysis page, lifted out so the item workspace History tab
 * shows the same figures rather than a second, drifting version of them. It renders no item name --
 * both callers already have a header saying which item this is.
 */
@Component({
  selector: 'his-inventory-item-movement-analysis',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, FormsModule, SelectModule, TableModule, TranslatePipe, LocalizedNamePipe],
  template: `
    <div class="item-movement-analysis__body">
      <div class="item-movement-analysis__toolbar">
        @if (analysis(); as analysis) {
          <p class="item-movement-analysis__subtitle">
            {{ 'itemMovementAnalysis.subtitlePrefix' | translate }} {{ analysis.monthsAnalyzed }}
            {{ 'itemMovementAnalysis.subtitleSuffix' | translate }}
          </p>
        } @else {
          <span></span>
        }

        <label class="item-movement-analysis__period" for="item-movement-analysis-period">
          <span class="item-movement-analysis__period-label">{{ 'itemMovementAnalysis.period' | translate }}</span>
          <p-select
            inputId="item-movement-analysis-period"
            [options]="periodOptions"
            optionLabel="label"
            optionValue="value"
            [ngModel]="monthsBack()"
            (ngModelChange)="onPeriodChange($event)"
          />
        </label>
      </div>

      @if (analysis(); as analysis) {
        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--success">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              {{ 'itemMovementAnalysis.currentStock' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ analysis.currentStockOnHand }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-calendar" aria-hidden="true"></i></span>
              {{ 'itemMovementAnalysis.daysOfStockRemaining' | translate }}
            </span>
            <span class="inventory-kpi-card__value">
              {{ analysis.daysOfStockRemaining !== null ? (analysis.daysOfStockRemaining | number: '1.0-0') : '—' }}
            </span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-sync" aria-hidden="true"></i></span>
              {{ 'itemMovementAnalysis.turnoverRate' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ analysis.turnoverRate | number: '1.1-1' }}×</span>
          </div>
          <div
            class="inventory-kpi-card"
            [class.inventory-kpi-card--success]="analysis.periodOverPeriodIssueTrendPercent > 0"
            [class.inventory-kpi-card--danger]="analysis.periodOverPeriodIssueTrendPercent < 0"
          >
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon">
                <i
                  [class.pi-arrow-up]="analysis.periodOverPeriodIssueTrendPercent >= 0"
                  [class.pi-arrow-down]="analysis.periodOverPeriodIssueTrendPercent < 0"
                  class="pi"
                  aria-hidden="true"
                ></i>
              </span>
              {{ 'itemMovementAnalysis.issueTrendVsPrior' | translate }}
            </span>
            <span class="inventory-kpi-card__value">
              {{ analysis.periodOverPeriodIssueTrendPercent > 0 ? '+' : ''
              }}{{ analysis.periodOverPeriodIssueTrendPercent | number: '1.0-0' }}%
            </span>
          </div>
        </div>

        <div class="item-movement-analysis__card">
          <div class="item-movement-analysis__card-header">
            <span class="item-movement-analysis__card-title">
              {{ 'itemMovementAnalysis.monthlyMovement' | translate }}
            </span>
            @if (analysis.peakIssueMonth !== null) {
              <span class="item-movement-analysis__peak">
                {{ 'itemMovementAnalysis.peakIssueMonth' | translate }}: {{ monthLabel(analysis.peakIssueMonth) }}
                {{ analysis.peakIssueYear }} ({{ analysis.peakIssueQuantity }}
                {{ 'itemMovementAnalysis.issued' | translate }})
              </span>
            }
          </div>

          <div class="item-movement-analysis__chart">
            @for (month of analysis.monthlyBreakdown; track month.year + '-' + month.month) {
              <div class="item-movement-analysis__bar-group" [title]="barTooltip(month)">
                <div class="item-movement-analysis__bars">
                  <div
                    class="item-movement-analysis__bar item-movement-analysis__bar--received"
                    [style.height.%]="barHeight(month.receivedQuantity)"
                  ></div>
                  <div
                    class="item-movement-analysis__bar item-movement-analysis__bar--issued"
                    [style.height.%]="barHeight(month.issuedQuantity)"
                  ></div>
                </div>
                <span class="item-movement-analysis__bar-label">{{ monthLabel(month.month) }}</span>
              </div>
            }
          </div>

          <div class="item-movement-analysis__legend">
            <span class="item-movement-analysis__legend-item">
              <span
                class="item-movement-analysis__legend-swatch item-movement-analysis__legend-swatch--received"
              ></span>
              {{ 'itemMovementAnalysis.received' | translate }}
            </span>
            <span class="item-movement-analysis__legend-item">
              <span class="item-movement-analysis__legend-swatch item-movement-analysis__legend-swatch--issued"></span>
              {{ 'itemMovementAnalysis.issued' | translate }}
            </span>
          </div>
        </div>

        <div class="item-movement-analysis__card">
          <div class="item-movement-analysis__card-header">
            <span class="item-movement-analysis__card-title">
              {{ 'itemMovementAnalysis.stockByWarehouse' | translate }}
            </span>
          </div>

          <p-table [value]="analysis.warehouseBreakdown" dataKey="warehouseId" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th class="inventory-numeric">{{ 'stockOverview.columnOnHand' | translate }}</th>
                <th class="inventory-numeric">{{ 'itemMovementAnalysis.receivedPeriod' | translate }}</th>
                <th class="inventory-numeric">{{ 'itemMovementAnalysis.issuedPeriod' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-warehouse>
              <tr>
                <td>
                  {{ warehouse.warehouseCode }} —
                  {{ warehouse.warehouseName | localizedName: warehouse.warehouseArabicName }}
                </td>
                <td class="inventory-numeric">{{ warehouse.quantityOnHand }}</td>
                <td class="inventory-numeric">{{ warehouse.periodReceived }}</td>
                <td class="inventory-numeric">{{ warehouse.periodIssued }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="4">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-building" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'itemMovementAnalysis.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'itemMovementAnalysis.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      } @else if (loading()) {
        <p class="item-movement-analysis__loading">{{ 'common.loading' | translate }}</p>
      }
    </div>
  `,
  styleUrl: './item-movement-analysis.component.scss',
})
export class ItemMovementAnalysisComponent {
  private readonly ledgerService = inject(LedgerService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly itemId = input.required<string>();

  /** Lets a host render its own heading from the figures without fetching them a second time. */
  readonly loaded = output<ItemMovementAnalysis>();

  protected readonly periodOptions = [3, 6, 12, 24].map((value) => ({
    label: `${value} ${this.translate.instant('itemMovementAnalysis.months')}`,
    value,
  }));

  protected readonly analysis = signal<ItemMovementAnalysis | null>(null);
  protected readonly loading = signal(false);
  protected readonly monthsBack = signal(12);

  protected readonly maxMonthlyQuantity = computed(() => {
    const analysis = this.analysis();

    if (!analysis || analysis.monthlyBreakdown.length === 0) {
      return 1;
    }

    return Math.max(1, ...analysis.monthlyBreakdown.flatMap((m) => [m.receivedQuantity, m.issuedQuantity]));
  });

  constructor() {
    // Both the item and the window are read here, so changing either refetches -- and a required
    // input is not readable until Angular has set it, which rules out the constructor body.
    effect(() => {
      const itemId = this.itemId();
      const monthsBack = this.monthsBack();

      this.load(itemId, monthsBack);
    });
  }

  protected monthLabel(month: number): string {
    return MONTH_LABELS[month - 1] ?? String(month);
  }

  protected barHeight(quantity: number): number {
    return (quantity / this.maxMonthlyQuantity()) * 100;
  }

  protected barTooltip(month: MonthlyMovement): string {
    const received = this.translate.instant('itemMovementAnalysis.tooltipReceived');
    const issued = this.translate.instant('itemMovementAnalysis.tooltipIssued');
    const balance = this.translate.instant('itemMovementAnalysis.tooltipBalance');
    return `${this.monthLabel(month.month)} ${month.year}: ${received} ${month.receivedQuantity}, ${issued} ${month.issuedQuantity}, ${balance} ${month.endOfMonthBalance}`;
  }

  protected onPeriodChange(monthsBack: number): void {
    this.monthsBack.set(monthsBack);
  }

  private load(itemId: string, monthsBack: number): void {
    this.loading.set(true);

    this.ledgerService.getItemMovementAnalysis(itemId, monthsBack).subscribe({
      next: (analysis) => {
        this.analysis.set(analysis);
        this.loading.set(false);
        this.loaded.emit(analysis);
      },
      error: () => {
        this.toastService.error(this.translate.instant('itemMovementAnalysis.loadError'));
        this.loading.set(false);
      },
    });
  }
}
