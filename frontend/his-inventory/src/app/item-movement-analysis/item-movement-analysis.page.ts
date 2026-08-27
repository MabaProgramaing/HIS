import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemMovementAnalysis, MonthlyMovement } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';

const MONTH_LABELS = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec',
];

@Component({
  selector: 'his-inventory-item-movement-analysis-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DecimalPipe,
    FormsModule,
    ButtonModule,
    SelectModule,
    TableModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="item-movement-analysis">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'items.form.backToItems' | translate"
          routerLink="/items"
        />

        @if (analysis(); as analysis) {
          <header class="item-movement-analysis__header">
            <div>
              <h1>{{ analysis.itemCode }} — {{ analysis.itemName | localizedName: analysis.itemArabicName }}</h1>
              <p class="item-movement-analysis__subtitle">
                {{ 'itemMovementAnalysis.subtitlePrefix' | translate }} {{ analysis.monthsAnalyzed }} {{ 'itemMovementAnalysis.subtitleSuffix' | translate }}
              </p>
            </div>
            <p-select
              [options]="periodOptions"
              optionLabel="label"
              optionValue="value"
              [ngModel]="monthsBack()"
              (ngModelChange)="onPeriodChange($event)"
            />
          </header>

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
                {{ analysis.periodOverPeriodIssueTrendPercent > 0 ? '+' : '' }}{{ analysis.periodOverPeriodIssueTrendPercent | number: '1.0-0' }}%
              </span>
            </div>
          </div>

          <div class="item-movement-analysis__card">
            <div class="item-movement-analysis__card-header">
              <span class="item-movement-analysis__card-title">{{ 'itemMovementAnalysis.monthlyMovement' | translate }}</span>
              @if (analysis.peakIssueMonth !== null) {
                <span class="item-movement-analysis__peak">
                  {{ 'itemMovementAnalysis.peakIssueMonth' | translate }}: {{ monthLabel(analysis.peakIssueMonth) }} {{ analysis.peakIssueYear }}
                  ({{ analysis.peakIssueQuantity }} {{ 'itemMovementAnalysis.issued' | translate }})
                </span>
              }
            </div>

            <div class="item-movement-analysis__chart">
              @for (month of analysis.monthlyBreakdown; track month.year + '-' + month.month) {
                <div class="item-movement-analysis__bar-group" [title]="barTooltip(month)">
                  <div class="item-movement-analysis__bars">
                    <div class="item-movement-analysis__bar item-movement-analysis__bar--received" [style.height.%]="barHeight(month.receivedQuantity)"></div>
                    <div class="item-movement-analysis__bar item-movement-analysis__bar--issued" [style.height.%]="barHeight(month.issuedQuantity)"></div>
                  </div>
                  <span class="item-movement-analysis__bar-label">{{ monthLabel(month.month) }}</span>
                </div>
              }
            </div>

            <div class="item-movement-analysis__legend">
              <span class="item-movement-analysis__legend-item">
                <span class="item-movement-analysis__legend-swatch item-movement-analysis__legend-swatch--received"></span>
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
              <span class="item-movement-analysis__card-title">{{ 'itemMovementAnalysis.stockByWarehouse' | translate }}</span>
            </div>

            <p-table [value]="analysis.warehouseBreakdown" dataKey="warehouseId" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.warehouse' | translate }}</th>
                  <th class="item-movement-analysis__qty-col">{{ 'stockOverview.columnOnHand' | translate }}</th>
                  <th class="item-movement-analysis__qty-col">{{ 'itemMovementAnalysis.receivedPeriod' | translate }}</th>
                  <th class="item-movement-analysis__qty-col">{{ 'itemMovementAnalysis.issuedPeriod' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-warehouse>
                <tr>
                  <td>{{ warehouse.warehouseCode }} — {{ warehouse.warehouseName | localizedName: warehouse.warehouseArabicName }}</td>
                  <td class="item-movement-analysis__qty-col">{{ warehouse.quantityOnHand }}</td>
                  <td class="item-movement-analysis__qty-col">{{ warehouse.periodReceived }}</td>
                  <td class="item-movement-analysis__qty-col">{{ warehouse.periodIssued }}</td>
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
    </gl-app-shell-layout>
  `,
  styleUrl: './item-movement-analysis.page.scss',
})
export class ItemMovementAnalysisPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly periodOptions = [
    { label: `3 ${this.translate.instant('itemMovementAnalysis.months')}`, value: 3 },
    { label: `6 ${this.translate.instant('itemMovementAnalysis.months')}`, value: 6 },
    { label: `12 ${this.translate.instant('itemMovementAnalysis.months')}`, value: 12 },
    { label: `24 ${this.translate.instant('itemMovementAnalysis.months')}`, value: 24 },
  ];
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

  private itemId: string | null = null;

  constructor() {
    this.itemId = this.route.snapshot.paramMap.get('itemId');

    if (this.itemId) {
      this.load(this.itemId);
    }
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

    if (this.itemId) {
      this.load(this.itemId);
    }
  }

  private load(itemId: string): void {
    this.loading.set(true);

    this.ledgerService.getItemMovementAnalysis(itemId, this.monthsBack()).subscribe({
      next: (analysis) => {
        this.analysis.set(analysis);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('itemMovementAnalysis.loadError'));
        this.loading.set(false);
      },
    });
  }
}
