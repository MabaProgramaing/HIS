import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, LocalizedNamePipe, StockCodePipe,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ExpiringStockLine, ExpiringStockReport } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

@Component({
  selector: 'his-inventory-expiring-stock-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    FormsModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    SelectModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
    StockCodePipe,
  ],
  // DatePipe is used from the `columns()` cell callback now (not the template).
  providers: [DatePipe],
  template: `
    <his-inventory-page [title]="'expiringStock.title' | translate"
      [subtitle]="'expiringStock.subtitle' | translate"
    >

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-circle" aria-hidden="true"></i></span>
              {{ 'expiringStock.expiringLots' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.totalRows ?? 0 }}</span>
          </div>
        </div>

        <gl-data-table
          [items]="report()?.lines ?? []"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'lotNumber'"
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

            <p-select
              [options]="withinDaysOptions"
              optionLabel="label"
              optionValue="value"
              [ngModel]="withinDays()"
              (ngModelChange)="onWithinDaysChange($event)"
            />
          </ng-template>

          <ng-template glCell="item" let-line>
            <span class="expiring-stock__code">{{ line.warehouseCode | glStockCode: line.itemCode }}</span>
            <span class="expiring-stock__item-name">{{ line.itemName | localizedName: line.itemArabicName }}</span>
          </ng-template>

          <ng-template glCell="daysLeft" let-line>
            <p-tag [severity]="daysLeftSeverity(line)" [value]="daysLeftLabel(line)" />
          </ng-template>
        </gl-data-table>
      </his-inventory-page>
  `,
  styleUrl: './expiring-stock.page.scss',
})
export class ExpiringStockPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly withinDaysOptions = [
    { label: this.translate.instant('expiringStock.next30Days'), value: 30 },
    { label: this.translate.instant('expiringStock.next60Days'), value: 60 },
    { label: this.translate.instant('expiringStock.next90Days'), value: 90 },
    { label: this.translate.instant('expiringStock.next180Days'), value: 180 },
  ];

  protected readonly report = signal<ExpiringStockReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly withinDays = signal(90);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
  ]);

  protected readonly columns = computed<DataTableColumn<ExpiringStockLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true, exportable: false },
      {
        key: 'warehouse',
        header: this.translate.instant('common.warehouse'),
        cell: (row) => `${row.warehouseCode} — ${row.warehouseName}`,
      },
      { key: 'lotNumber', header: this.translate.instant('expiringStock.lotNumber'), cell: (row) => row.lotNumber || '—' },
      {
        key: 'expiryDate',
        header: this.translate.instant('expiringStock.expiryDate'),
        cell: (row) => this.datePipe.transform(row.expiryDate, 'mediumDate') ?? '',
      },
      { key: 'daysLeft', header: this.translate.instant('expiringStock.daysLeft'), exportable: false },
      { key: 'quantityOnHand', header: this.translate.instant('stockOverview.columnOnHand'), cell: (row) => String(row.quantityOnHand) },
    ];
  });

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const warehouseId = this.warehouseId();
    if (warehouseId) {
      const option = this.warehouseOptions().find((o) => o.value === warehouseId);
      if (option) summary.push(option.label);
    }
    summary.push(this.withinDaysOptions.find((o) => o.value === this.withinDays())?.label ?? '');
    return summary.filter(Boolean);
  });

  protected clearFiltersPanel(): void {
    this.warehouseId.set(null);
    this.withinDays.set(90);
    this.load();
  }

  constructor() {
    // A dashboard tile (HIS-061) arrives with the window it promised in the URL.
    const days = Number(inject(ActivatedRoute).snapshot.queryParamMap.get('days'));
    if (Number.isInteger(days) && days > 0) {
      this.withinDays.set(days);
    }

    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
        ...warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
    });

    this.load();
  }

  protected daysLeftLabel(line: ExpiringStockLine): string {
    if (line.daysUntilExpiry < 0) {
      return `${this.translate.instant('expiringStock.expiredPrefix')} ${Math.abs(line.daysUntilExpiry)}${this.translate.instant('expiringStock.daysAgoSuffix')}`;
    }

    return `${line.daysUntilExpiry}${this.translate.instant('expiringStock.daysLeftSuffix')}`;
  }

  protected daysLeftSeverity(line: ExpiringStockLine): 'danger' | 'warn' | 'info' {
    if (line.daysUntilExpiry <= 0) {
      return 'danger';
    }

    if (line.daysUntilExpiry <= 30) {
      return 'warn';
    }

    return 'info';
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

  protected onWithinDaysChange(withinDays: number): void {
    this.withinDays.set(withinDays);
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.ledgerService.getExpiringStock(this.warehouseId(), this.withinDays(), this.search() || null).subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('expiringStock.loadError'));
        this.loading.set(false);
      },
    });
  }
}
