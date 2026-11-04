import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DataTableCellDirective, DataTableComponent, LocalizedNamePipe, StockCodePipe, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { DatePickerModule } from 'primeng/datepicker';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  InventoryTurnoverLine,
  InventoryTurnoverReport,
  OpenCommitment,
  OpenCommitmentsReport,
  PurchaseAnalysisLine,
  PurchaseAnalysisReport,
  StockAgingLine,
  StockAgingReport,
} from './spec-report.models';
import { SpecReportService } from './spec-report.service';

@Component({
  selector: 'his-inventory-spec-reports-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    FormsModule,
    DatePipe,
    DecimalPipe,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
    StockCodePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.specReports' | translate"
      [subtitle]="'specReports.subtitle' | translate"
    >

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
                <gl-data-table [items]="aging()?.lines ?? []" [columns]="agingColumns()" [lazy]="false" [rowKey]="'itemId'">
                  <ng-template glCell="item" let-row>
                    <span class="reports__code">{{ row.warehouseCode | glStockCode: row.itemCode }}</span>
                    <span class="reports__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                  </ng-template>
                  <ng-template glCell="onHand" let-row>{{ row.quantityOnHand | number }}</ng-template>
                  <ng-template glCell="oldestAge" let-row>
                    <span [class.reports__aged]="row.oldestReceiptAgeDays > 90">{{ row.oldestReceiptAgeDays }}</span>
                  </ng-template>
                  <ng-template glCell="bucket0" let-row>{{ row.buckets[0]?.quantity ?? 0 | number }}</ng-template>
                  <ng-template glCell="bucket1" let-row>{{ row.buckets[1]?.quantity ?? 0 | number }}</ng-template>
                  <ng-template glCell="bucket2" let-row>{{ row.buckets[2]?.quantity ?? 0 | number }}</ng-template>
                  <ng-template glCell="bucket3" let-row>{{ row.buckets[3]?.quantity ?? 0 | number }}</ng-template>
                  <ng-template glCell="bucket4" let-row>{{ row.buckets[4]?.quantity ?? 0 | number }}</ng-template>
                  <ng-template glCell="value" let-row>
                    @if (row.totalValue !== null) {
                      {{ row.totalValue | number: '1.2-2' }}
                    } @else {
                      <span class="reports__muted">{{ 'specReports.unknownCost' | translate }}</span>
                    }
                  </ng-template>
                </gl-data-table>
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
                <gl-data-table [items]="turnover()?.lines ?? []" [columns]="turnoverColumns()" [lazy]="false" [rowKey]="'itemId'">
                  <ng-template glCell="item" let-row>
                    <span class="reports__code">{{ row.itemCode }}</span>
                    <span class="reports__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                  </ng-template>
                  <ng-template glCell="consumed" let-row>{{ row.consumedQuantity | number }}</ng-template>
                  <ng-template glCell="onHand" let-row>{{ row.averageStockOnHand | number }}</ng-template>
                  <ng-template glCell="turnoverRatio" let-row>
                    @if (row.turnoverRatio !== null) {
                      {{ row.turnoverRatio | number: '1.2-2' }}
                    } @else {
                      <span class="reports__muted">{{ 'specReports.notStocked' | translate }}</span>
                    }
                  </ng-template>
                  <ng-template glCell="daysOfStock" let-row>
                    {{ row.daysOfStockRemaining !== null ? (row.daysOfStockRemaining | number: '1.0-1') : '—' }}
                  </ng-template>
                </gl-data-table>
              </div>
            </p-tabpanel>

            <!-- Purchase analysis -->
            <p-tabpanel value="purchases">
              <p-message severity="info" [closable]="false">
                {{ 'specReports.purchaseExplainer' | translate }}
              </p-message>

              <div class="reports__card">
                <gl-data-table [items]="purchases()?.lines ?? []" [columns]="purchaseColumns()" [lazy]="false" [rowKey]="'supplierId'">
                  <ng-template glCell="supplier" let-row>{{ row.supplierName | localizedName: row.supplierArabicName }}</ng-template>
                  <ng-template glCell="orderedQuantity" let-row>{{ row.orderedQuantity | number }}</ng-template>
                  <ng-template glCell="receivedQuantity" let-row>{{ row.receivedQuantity | number }}</ng-template>
                  <ng-template glCell="averagePrice" let-row>
                    {{ row.averageUnitPrice !== null ? (row.averageUnitPrice | number: '1.2-4') : '—' }}
                  </ng-template>
                  <ng-template glCell="leadTime" let-row>
                    {{
                      row.averageLeadTimeDays !== null
                        ? (row.averageLeadTimeDays | number: '1.0-1') + ' ' + ('specReports.days' | translate)
                        : '—'
                    }}
                  </ng-template>
                  <ng-template glCell="priceVariances" let-row>
                    @if (row.linesWithPriceVariance > 0) {
                      <p-tag severity="warn" [value]="row.linesWithPriceVariance" />
                    } @else {
                      —
                    }
                  </ng-template>
                  <ng-template glCell="value" let-row>{{ row.totalValue | number: '1.2-2' }}</ng-template>
                </gl-data-table>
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
                <gl-data-table [items]="commitmentRows()" [columns]="commitmentColumns()" [lazy]="false" [rowKey]="'key'">
                  <ng-template glCell="document" let-row>
                    <span class="reports__code">{{ row.number }}</span>
                    <span class="reports__muted">{{ row.createdAt | date: 'mediumDate' }}</span>
                  </ng-template>
                  <ng-template glCell="item" let-row>
                    <span class="reports__code">{{ row.itemCode }}</span>
                    <span class="reports__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                  </ng-template>
                  <ng-template glCell="orderedQuantity" let-row>{{ row.orderedQuantity | number }}</ng-template>
                  <ng-template glCell="receivedQuantity" let-row>{{ row.receivedQuantity | number }}</ng-template>
                  <ng-template glCell="remaining" let-row>{{ row.remainingQuantity | number }}</ng-template>
                  <ng-template glCell="value" let-row>
                    {{ row.remainingValue !== null ? (row.remainingValue | number: '1.2-2') : '—' }}
                  </ng-template>
                </gl-data-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>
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

  protected readonly agingColumns = computed<DataTableColumn<StockAgingLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true, exportable: false },
      { key: 'warehouse', header: this.translate.instant('common.warehouse'), cell: (row) => row.warehouseName },
      { key: 'onHand', header: this.translate.instant('specReports.onHand'), exportable: false },
      { key: 'oldestAge', header: this.translate.instant('specReports.oldestAge'), exportable: false },
      { key: 'bucket0', header: '0-30', exportable: false },
      { key: 'bucket1', header: '31-90', exportable: false },
      { key: 'bucket2', header: '91-180', exportable: false },
      { key: 'bucket3', header: '181-365', exportable: false },
      { key: 'bucket4', header: '365+', exportable: false },
      { key: 'value', header: this.translate.instant('specReports.value'), exportable: false },
    ];
  });

  protected readonly turnoverColumns = computed<DataTableColumn<InventoryTurnoverLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true, exportable: false },
      { key: 'category', header: this.translate.instant('common.category'), cell: (row) => row.categoryName ?? '—' },
      { key: 'consumed', header: this.translate.instant('specReports.consumed'), exportable: false },
      { key: 'onHand', header: this.translate.instant('specReports.onHand'), exportable: false },
      { key: 'turnoverRatio', header: this.translate.instant('specReports.turnoverRatio'), exportable: false },
      { key: 'daysOfStock', header: this.translate.instant('specReports.daysOfStock'), exportable: false },
    ];
  });

  protected readonly purchaseColumns = computed<DataTableColumn<PurchaseAnalysisLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'supplier', header: this.translate.instant('common.supplier'), alwaysVisible: true, exportable: false },
      { key: 'orders', header: this.translate.instant('specReports.orders'), cell: (row) => String(row.orderCount) },
      { key: 'orderedQuantity', header: this.translate.instant('specReports.orderedQuantity'), exportable: false },
      { key: 'receivedQuantity', header: this.translate.instant('specReports.receivedQuantity'), exportable: false },
      { key: 'averagePrice', header: this.translate.instant('specReports.averagePrice'), exportable: false },
      { key: 'leadTime', header: this.translate.instant('specReports.leadTime'), exportable: false },
      { key: 'priceVariances', header: this.translate.instant('specReports.priceVariances'), exportable: false },
      { key: 'value', header: this.translate.instant('specReports.value'), exportable: false },
    ];
  });

  /** `OpenCommitment` has no single unique field (a PO can have several lines for the same item). */
  protected readonly commitmentRows = computed(() =>
    (this.commitments()?.lines ?? []).map((row, index) => ({ ...row, key: `${row.documentId}-${row.itemId}-${index}` })),
  );

  protected readonly commitmentColumns = computed<DataTableColumn<OpenCommitment & { key: string }>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'document', header: this.translate.instant('specReports.document'), alwaysVisible: true, exportable: false },
      { key: 'item', header: this.translate.instant('common.item'), exportable: false },
      { key: 'supplier', header: this.translate.instant('common.supplier'), cell: (row) => row.supplierName ?? '—' },
      { key: 'orderedQuantity', header: this.translate.instant('specReports.orderedQuantity'), exportable: false },
      { key: 'receivedQuantity', header: this.translate.instant('specReports.receivedQuantity'), exportable: false },
      { key: 'remaining', header: this.translate.instant('specReports.remaining'), exportable: false },
      { key: 'value', header: this.translate.instant('specReports.value'), exportable: false },
    ];
  });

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
