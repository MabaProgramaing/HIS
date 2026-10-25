import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, LocalizedNamePipe, StockCodePipe,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { StockValuationLine, StockValuationReport } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

@Component({
  selector: 'his-inventory-stock-valuation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    DecimalPipe,
    FormsModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    MessageModule,
    SelectModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
    StockCodePipe,
  ],
  template: `
    <his-inventory-page [title]="'stockValuation.title' | translate"
      [subtitle]="'stockValuation.subtitle' | translate"
    >

        <p-message
          [severity]="report()?.isApproximate === false ? 'info' : 'warn'"
          [closable]="false"
          styleClass="stock-valuation__disclaimer"
        >
          <strong>
            {{
              (report()?.isApproximate === false ? 'stockValuation.weightedAverageValuation' : 'stockValuation.approximateValuation')
                | translate
            }}
          </strong>
          {{ report()?.approximationNote ?? ('stockValuation.approximationNoteDefault' | translate) }}
        </p-message>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              {{ 'stockValuation.estimatedTotalValue' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.totalEstimatedValue ?? 0 | number: '1.2-2' }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list" aria-hidden="true"></i></span>
              {{ 'stockValuation.stockedLines' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.totalRows ?? 0 }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-question-circle" aria-hidden="true"></i></span>
              {{ 'stockValuation.unknownCost' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.rowsWithUnknownCost ?? 0 }}</span>
          </div>
        </div>

        <gl-data-table
          [items]="report()?.lines ?? []"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'itemId'"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFiltersPanel()"
        >
          <ng-template glFilters>
            <p-select
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="warehouseId()"
              (ngModelChange)="onWarehouseChange($event)"
              [placeholder]="'stockOverview.allWarehouses' | translate"
            />
          </ng-template>

          <ng-template glCell="item" let-line>
            <span class="stock-valuation__code">{{ line.warehouseCode | glStockCode: line.itemCode }}</span>
            <span class="stock-valuation__item-name">{{ line.itemName | localizedName: line.itemArabicName }}</span>
          </ng-template>

          <ng-template glCell="unitCost" let-line>
            @if (line.hasKnownCost) {
              {{ line.unitCost | number: '1.2-2' }}
            } @else {
              <p-tag severity="warn" [value]="'stockValuation.unknown' | translate" />
            }
          </ng-template>

          <ng-template glCell="costBasis" let-line>
            @if (line.costMethod === 'WeightedAverage') {
              <p-tag severity="success" [value]="'stockValuation.basisWeightedAverage' | translate" />
            } @else if (line.costMethod === 'ReceiptCost') {
              <p-tag severity="info" [value]="'stockValuation.basisLastReceipt' | translate" />
            } @else {
              <span class="stock-valuation__unknown">—</span>
            }
          </ng-template>

          <ng-template glCell="estimatedValue" let-line>
            @if (line.hasKnownCost) {
              {{ line.estimatedValue | number: '1.2-2' }}
            } @else {
              <span class="stock-valuation__unknown">—</span>
            }
          </ng-template>
        </gl-data-table>
      </his-inventory-page>
  `,
  styleUrl: './stock-valuation.page.scss',
})
export class StockValuationPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly report = signal<StockValuationReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
  ]);

  protected readonly columns = computed<DataTableColumn<StockValuationLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true, exportable: false },
      {
        key: 'warehouse',
        header: this.translate.instant('common.warehouse'),
        cell: (row) => `${row.warehouseCode} — ${row.warehouseName}`,
      },
      { key: 'quantityOnHand', header: this.translate.instant('stockOverview.columnOnHand'), cell: (row) => String(row.quantityOnHand) },
      { key: 'unitCost', header: this.translate.instant('stockValuation.unitCost'), exportable: false },
      { key: 'costBasis', header: this.translate.instant('stockValuation.costBasis'), exportable: false },
      { key: 'estimatedValue', header: this.translate.instant('stockValuation.estimatedValue'), exportable: false },
    ];
  });

  protected readonly activeFilterSummary = computed(() => {
    const warehouseId = this.warehouseId();
    if (!warehouseId) return [];
    const option = this.warehouseOptions().find((o) => o.value === warehouseId);
    return option ? [option.label] : [];
  });

  protected clearFiltersPanel(): void {
    this.warehouseId.set(null);
    this.load();
  }

  constructor() {
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
        ...warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
    });

    this.load();
  }

  protected onSearchChange(value: string): void {
    // gl-data-table's own search box already debounces before emitting this.
    this.search.set(value);
    this.load();
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.ledgerService.getStockValuation(this.warehouseId(), this.search() || null).subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('stockValuation.loadError'));
        this.loading.set(false);
      },
    });
  }
}
