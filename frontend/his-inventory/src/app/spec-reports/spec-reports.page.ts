import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  InventoryTurnoverReport,
  OpenCommitmentsReport,
  PurchaseAnalysisReport,
  StockAgingReport,
} from './spec-report.models';
import { SpecReportService } from './spec-report.service';

@Component({
  selector: 'his-inventory-spec-reports-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    InventoryNavComponent,
    FormsModule,
    DatePipe,
    DecimalPipe,
    DatePickerModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="reports">
        <header class="reports__header">
          <div>
            <h1>{{ 'nav.specReports' | translate }}</h1>
            <p class="reports__subtitle">{{ 'specReports.subtitle' | translate }}</p>
          </div>
        </header>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="aging">{{ 'specReports.stockAging' | translate }}</p-tab>
            <p-tab value="turnover">{{ 'specReports.turnover' | translate }}</p-tab>
            <p-tab value="purchases">{{ 'specReports.purchaseAnalysis' | translate }}</p-tab>
            <p-tab value="commitments">{{ 'specReports.openCommitments' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <!-- Stock aging -->
            <p-tabpanel value="aging">
              <div class="reports__filters">
                <div class="inventory-field">
                  <label for="aging-warehouse">{{ 'common.warehouse' | translate }}</label>
                  <p-select
                    inputId="aging-warehouse"
                    [options]="warehouseOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="warehouseId()"
                    (ngModelChange)="onWarehouseChange($event)"
                  />
                </div>
              </div>

              <div class="inventory-kpi-grid">
                <div class="inventory-kpi-card">
                  <span class="inventory-kpi-card__label">{{ 'specReports.totalValue' | translate }}</span>
                  <span class="inventory-kpi-card__value">{{ aging()?.totalValue ?? 0 | number: '1.2-2' }}</span>
                </div>
                <div class="inventory-kpi-card inventory-kpi-card--warning">
                  <span class="inventory-kpi-card__label">{{ 'specReports.valueOverNinety' | translate }}</span>
                  <span class="inventory-kpi-card__value">{{ aging()?.valueOverNinetyDays ?? 0 | number: '1.2-2' }}</span>
                </div>
              </div>

              <div class="reports__card">
                <p-table [value]="aging()?.lines ?? []" dataKey="itemId" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'common.warehouse' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.onHand' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.oldestAge' | translate }}</th>
                      <th class="inventory-numeric">0-30</th>
                      <th class="inventory-numeric">31-90</th>
                      <th class="inventory-numeric">91-180</th>
                      <th class="inventory-numeric">181-365</th>
                      <th class="inventory-numeric">365+</th>
                      <th class="inventory-numeric">{{ 'specReports.value' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>
                        <span class="reports__code">{{ row.itemCode }}</span>
                        <span class="reports__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                      </td>
                      <td>{{ row.warehouseName }}</td>
                      <td class="inventory-numeric">{{ row.quantityOnHand | number }}</td>
                      <td class="inventory-numeric" [class.reports__aged]="row.oldestReceiptAgeDays > 90">
                        {{ row.oldestReceiptAgeDays }}
                      </td>
                      @for (bucket of row.buckets; track bucket.label) {
                        <td class="inventory-numeric">{{ bucket.quantity | number }}</td>
                      }
                      <td class="inventory-numeric">
                        @if (row.totalValue !== null) {
                          {{ row.totalValue | number: '1.2-2' }}
                        } @else {
                          <span class="reports__muted">{{ 'specReports.unknownCost' | translate }}</span>
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="10">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-clock" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'specReports.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'specReports.agingEmptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <!-- Turnover -->
            <p-tabpanel value="turnover">
              <div class="reports__filters">
                <div class="inventory-field">
                  <label for="turnover-from">{{ 'specReports.periodStart' | translate }}</label>
                  <p-datepicker
                    inputId="turnover-from"
                    dateFormat="yy-mm-dd"
                    appendTo="body"
                    [ngModel]="periodStart()"
                    (ngModelChange)="onPeriodStartChange($event)"
                  />
                </div>
                <div class="inventory-field">
                  <label for="turnover-to">{{ 'specReports.periodEnd' | translate }}</label>
                  <p-datepicker
                    inputId="turnover-to"
                    dateFormat="yy-mm-dd"
                    appendTo="body"
                    [ngModel]="periodEnd()"
                    (ngModelChange)="onPeriodEndChange($event)"
                  />
                </div>
              </div>

              <p-message severity="info" [closable]="false">
                {{ 'specReports.turnoverExplainer' | translate }}
              </p-message>

              <div class="reports__card">
                <p-table [value]="turnover()?.lines ?? []" dataKey="itemId" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'common.category' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.consumed' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.onHand' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.turnoverRatio' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.daysOfStock' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>
                        <span class="reports__code">{{ row.itemCode }}</span>
                        <span class="reports__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                      </td>
                      <td>{{ row.categoryName ?? '—' }}</td>
                      <td class="inventory-numeric">{{ row.consumedQuantity | number }}</td>
                      <td class="inventory-numeric">{{ row.averageStockOnHand | number }}</td>
                      <td class="inventory-numeric">
                        @if (row.turnoverRatio !== null) {
                          {{ row.turnoverRatio | number: '1.2-2' }}
                        } @else {
                          <span class="reports__muted">{{ 'specReports.notStocked' | translate }}</span>
                        }
                      </td>
                      <td class="inventory-numeric">
                        {{ row.daysOfStockRemaining !== null ? (row.daysOfStockRemaining | number: '1.0-1') : '—' }}
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-sync" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'specReports.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'specReports.turnoverEmptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <!-- Purchase analysis -->
            <p-tabpanel value="purchases">
              <p-message severity="info" [closable]="false">
                {{ 'specReports.purchaseExplainer' | translate }}
              </p-message>

              <div class="reports__card">
                <p-table [value]="purchases()?.lines ?? []" dataKey="supplierId" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.supplier' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.orders' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.orderedQuantity' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.receivedQuantity' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.averagePrice' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.leadTime' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.priceVariances' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.value' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.supplierName | localizedName: row.supplierArabicName }}</td>
                      <td class="inventory-numeric">{{ row.orderCount }}</td>
                      <td class="inventory-numeric">{{ row.orderedQuantity | number }}</td>
                      <td class="inventory-numeric">{{ row.receivedQuantity | number }}</td>
                      <td class="inventory-numeric">
                        {{ row.averageUnitPrice !== null ? (row.averageUnitPrice | number: '1.2-4') : '—' }}
                      </td>
                      <td class="inventory-numeric">
                        {{
                          row.averageLeadTimeDays !== null
                            ? (row.averageLeadTimeDays | number: '1.0-1') + ' ' + ('specReports.days' | translate)
                            : '—'
                        }}
                      </td>
                      <td class="inventory-numeric">
                        @if (row.linesWithPriceVariance > 0) {
                          <p-tag severity="warn" [value]="row.linesWithPriceVariance" />
                        } @else {
                          —
                        }
                      </td>
                      <td class="inventory-numeric">{{ row.totalValue | number: '1.2-2' }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="8">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-shopping-cart" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'specReports.emptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'specReports.purchaseEmptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <!-- Open commitments -->
            <p-tabpanel value="commitments">
              <div class="inventory-kpi-grid">
                <div class="inventory-kpi-card">
                  <span class="inventory-kpi-card__label">{{ 'specReports.openOrders' | translate }}</span>
                  <span class="inventory-kpi-card__value">{{ commitments()?.openPurchaseOrderCount ?? 0 }}</span>
                </div>
                <div class="inventory-kpi-card">
                  <span class="inventory-kpi-card__label">{{ 'specReports.openRequisitions' | translate }}</span>
                  <span class="inventory-kpi-card__value">{{ commitments()?.openRequisitionCount ?? 0 }}</span>
                </div>
                <div class="inventory-kpi-card">
                  <span class="inventory-kpi-card__label">{{ 'specReports.remainingValue' | translate }}</span>
                  <span class="inventory-kpi-card__value">{{ commitments()?.totalRemainingValue ?? 0 | number: '1.2-2' }}</span>
                </div>
              </div>

              <div class="reports__card">
                <p-table [value]="commitments()?.lines ?? []" dataKey="purchaseOrderLineId" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'specReports.document' | translate }}</th>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'common.supplier' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.orderedQuantity' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.receivedQuantity' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.remaining' | translate }}</th>
                      <th class="inventory-numeric">{{ 'specReports.value' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>
                        <span class="reports__code">{{ row.number }}</span>
                        <span class="reports__muted">{{ row.createdAt | date: 'mediumDate' }}</span>
                      </td>
                      <td>
                        <span class="reports__code">{{ row.itemCode }}</span>
                        <span class="reports__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                      </td>
                      <td>{{ row.supplierName ?? '—' }}</td>
                      <td class="inventory-numeric">{{ row.orderedQuantity | number }}</td>
                      <td class="inventory-numeric">{{ row.receivedQuantity | number }}</td>
                      <td class="inventory-numeric">{{ row.remainingQuantity | number }}</td>
                      <td class="inventory-numeric">
                        {{ row.remainingValue !== null ? (row.remainingValue | number: '1.2-2') : '—' }}
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="7">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'specReports.noCommitmentsTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'specReports.noCommitmentsSubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './spec-reports.page.scss',
})
export class SpecReportsPage {
  private readonly reportService = inject(SpecReportService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<'aging' | 'turnover' | 'purchases' | 'commitments'>('aging');

  protected readonly aging = signal<StockAgingReport | null>(null);
  protected readonly turnover = signal<InventoryTurnoverReport | null>(null);
  protected readonly purchases = signal<PurchaseAnalysisReport | null>(null);
  protected readonly commitments = signal<OpenCommitmentsReport | null>(null);

  protected readonly warehouseId = signal<string | null>(null);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([]);

  // Defaults to the last ninety days, which is the window a turnover figure is usually read over.
  protected readonly periodStart = signal(daysAgo(90));
  protected readonly periodEnd = signal(new Date());

  constructor() {
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
        ...warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
    });

    this.loadAging();
  }

  protected onTabChange(value: unknown): void {
    const tab = value as 'aging' | 'turnover' | 'purchases' | 'commitments';
    this.activeTab.set(tab);

    if (tab === 'aging') this.loadAging();
    if (tab === 'turnover') this.loadTurnover();
    if (tab === 'purchases') this.loadPurchases();
    if (tab === 'commitments') this.loadCommitments();
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.loadAging();
  }

  protected onPeriodStartChange(date: Date): void {
    this.periodStart.set(date);
    this.reloadPeriodReports();
  }

  protected onPeriodEndChange(date: Date): void {
    this.periodEnd.set(date);
    this.reloadPeriodReports();
  }

  private reloadPeriodReports(): void {
    if (this.activeTab() === 'turnover') this.loadTurnover();
    if (this.activeTab() === 'purchases') this.loadPurchases();
  }

  private loadAging(): void {
    this.reportService.getStockAging(this.warehouseId()).subscribe({
      next: (report) => this.aging.set(report),
      error: () => this.toastService.error(this.translate.instant('specReports.loadError')),
    });
  }

  private loadTurnover(): void {
    this.reportService
      .getInventoryTurnover(toDateOnly(this.periodStart()), toDateOnly(this.periodEnd()), this.warehouseId())
      .subscribe({
        next: (report) => this.turnover.set(report),
        error: () => this.toastService.error(this.translate.instant('specReports.loadError')),
      });
  }

  private loadPurchases(): void {
    this.reportService
      .getPurchaseAnalysis(toDateOnly(this.periodStart()), toDateOnly(this.periodEnd()), null)
      .subscribe({
        next: (report) => this.purchases.set(report),
        error: () => this.toastService.error(this.translate.instant('specReports.loadError')),
      });
  }

  private loadCommitments(): void {
    this.reportService.getOpenCommitments(null).subscribe({
      next: (report) => this.commitments.set(report),
      error: () => this.toastService.error(this.translate.instant('specReports.loadError')),
    });
  }
}

/** The API takes a plain date; sending an ISO instant would shift the day across time zones. */
function toDateOnly(date: Date): string {
  const month = `${date.getMonth() + 1}`.padStart(2, '0');
  const day = `${date.getDate()}`.padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

function daysAgo(days: number): Date {
  const date = new Date();
  date.setDate(date.getDate() - days);
  return date;
}
