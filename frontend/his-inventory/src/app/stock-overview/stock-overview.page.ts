import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  DataTableComponent, DataTableFiltersDirective, LocalizedNamePipe, ToastService, composeStockCode,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { AdjustStockDrawerComponent } from '../shared/adjust-stock-drawer.component';
import { StockOverviewLine } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

/** A stock-overview row plus the composed identifier the table sorts/filters/exports by. */
type StockOverviewRow = StockOverviewLine & { stockCode: string };

@Component({
  selector: 'his-inventory-stock-overview-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    AdjustStockDrawerComponent,
    FormsModule,
    ButtonModule,
    CheckboxModule,
    DataTableComponent,
    DataTableFiltersDirective,
    SelectModule,
    TranslatePipe,
  ],
  // LocalizedNamePipe is used from the `columns()` cell callbacks now (not the template).
  providers: [LocalizedNamePipe],
  template: `
    <his-inventory-page [title]="'stockOverview.title' | translate">
      <p-button
        actions
        severity="secondary"
        [outlined]="true"
        [label]="'stockOverview.postReverseTransaction' | translate"
        routerLink="/ledger"
      />

      <gl-data-table
        [items]="rows()"
        [columns]="columns()"
        [loading]="loading()"
        [lazy]="false"
        [rowKey]="'stockCode'"
        [scrollable]="true"
        [scrollHeight]="'60vh'"
        [virtualScroll]="virtualScrollEnabled()"
        [virtualScrollItemSize]="virtualRowHeight"
        [searchable]="true"
        [search]="search()"
        (searchChange)="onSearchChange($event)"
        [showFiltersButton]="true"
        [activeFilterSummary]="filterSummary()"
        (clearFilters)="clearFilters()"
        [rowActions]="rowActions()"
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

          <label class="inventory-checkbox" for="stock-overview-show-zero">
            <p-checkbox
              inputId="stock-overview-show-zero"
              [ngModel]="!excludeZeroBalance()"
              (ngModelChange)="onShowZeroChange($event)"
              [binary]="true"
            />
            {{ 'stockOverview.showZeroBalances' | translate }}
          </label>
        </ng-template>
      </gl-data-table>
    </his-inventory-page>

    <his-inventory-adjust-stock-drawer
      [(visible)]="adjustDrawerOpen"
      [item]="adjustTarget()"
      [warehouses]="adjustWarehouses()"
      (posted)="onAdjustmentPosted()"
    />
  `,
})
export class StockOverviewPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly localizedName = inject(LocalizedNamePipe);

  /**
   * Virtual scroll only past the point where it pays for itself. Below this the DOM cost is
   * irrelevant and windowing just adds a fixed row height constraint for nothing.
   */
  protected readonly virtualScrollThreshold = 150;

  /**
   * Row height in px. Virtual scroll needs one number that fits every row, which is why this is
   * applied here and not on pages like warehouse shortages, whose rows stack a code, a name and a
   * fill bar and so are not all the same height.
   */
  protected readonly virtualRowHeight = 44;

  protected readonly lines = signal<StockOverviewLine[]>([]);

  /**
   * The rows as the table reads them: every line plus the composed identifier, which also doubles
   * as `rowKey` -- unlike `itemId`, it is unique per row since the same item appears once per
   * warehouse.
   */
  protected readonly rows = computed<StockOverviewRow[]>(() =>
    this.lines().map((line) => ({ ...line, stockCode: composeStockCode(line.warehouseCode, line.itemCode) })),
  );

  protected readonly virtualScrollEnabled = computed(() => this.rows().length > this.virtualScrollThreshold);

  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly excludeZeroBalance = signal(true);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
  ]);

  protected readonly adjustDrawerOpen = signal(false);
  protected readonly adjustTarget = signal<{ id: string; code: string; name: string } | null>(null);

  /** The warehouse options minus the "all warehouses" entry, which is a filter rather than a target. */
  protected readonly adjustWarehouses = computed(() =>
    this.warehouseOptions()
      .filter((option): option is { label: string; value: string } => option.value !== null),
  );

  protected readonly columns = computed<DataTableColumn<StockOverviewRow>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'stockCode', header: this.translate.instant('stockOverview.columnStockCode'), alwaysVisible: true },
      {
        key: 'itemName',
        header: this.translate.instant('stockOverview.columnItemName'),
        cell: (row) => this.localizedName.transform(row.itemName, row.itemArabicName),
      },
      {
        key: 'warehouse',
        header: this.translate.instant('common.warehouse'),
        cell: (row) => `${row.warehouseCode} — ${this.localizedName.transform(row.warehouseName, row.warehouseArabicName)}`,
      },
      {
        key: 'quantityOnHand',
        header: this.translate.instant('stockOverview.columnOnHand'),
        cell: (row) => String(row.quantityOnHand),
      },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<StockOverviewRow>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sliders-h',
        label: this.translate.instant('adjustStockDrawer.title'),
        onClick: (row) => this.openAdjust(row),
      },
    ];
  });

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];
    const warehouseId = this.warehouseId();

    if (warehouseId) {
      const option = this.warehouseOptions().find((o) => o.value === warehouseId);
      if (option) {
        chips.push(option.label);
      }
    }

    if (!this.excludeZeroBalance()) {
      chips.push(this.translate.instant('stockOverview.showZeroBalances'));
    }

    return chips;
  });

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

  protected onShowZeroChange(showZero: boolean): void {
    this.excludeZeroBalance.set(!showZero);
    this.load();
  }

  protected clearFilters(): void {
    this.warehouseId.set(null);
    this.excludeZeroBalance.set(true);
    this.load();
  }

  protected openAdjust(row: StockOverviewRow): void {
    this.adjustTarget.set({ id: row.itemId, code: row.itemCode, name: row.itemName });
    this.adjustDrawerOpen.set(true);
  }

  protected onAdjustmentPosted(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.ledgerService.getStockOverview(this.search() || null, this.warehouseId(), this.excludeZeroBalance()).subscribe({
      next: (lines) => {
        this.lines.set(lines);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('stockOverview.loadError'));
        this.loading.set(false);
      },
    });
  }
}
