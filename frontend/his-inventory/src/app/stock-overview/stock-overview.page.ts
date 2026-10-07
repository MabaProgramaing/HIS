import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LocalizedNamePipe, ToastService, composeStockCode } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { SortIcon, TableModule } from 'primeng/table';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { AdjustStockDrawerComponent } from '../shared/adjust-stock-drawer.component';
import { StockOverviewLine } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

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
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    SortIcon,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'stockOverview.title' | translate">
      <p-button
        actions
        severity="secondary"
        [outlined]="true"
        [label]="'stockOverview.postReverseTransaction' | translate"
        routerLink="/ledger"
      />

      <div class="stock-overview">

        <div class="stock-overview__filters">
          <p-iconfield class="stock-overview__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'stockOverview.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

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
        </div>

        <!-- Sorting reorders the rows this query returned, not the whole catalogue -- the filters
             above are what narrow the result set. Said out loud in the caption below rather than
             left implicit, because someone who sorts and does not see a drug must not conclude the
             hospital has none of it. -->
        <p-table
          [value]="rows()"
          [loading]="loading()"
          dataKey="itemId"
          styleClass="inventory-table"
          [rowHover]="true"
          [scrollable]="true"
          scrollHeight="60vh"
          [virtualScroll]="rows().length > virtualScrollThreshold"
          [virtualScrollItemSize]="virtualRowHeight"
        >
          <ng-template #header>
            <tr>
              <th pSortableColumn="stockCode">
                {{ 'stockOverview.columnStockCode' | translate }}<p-sort-icon field="stockCode" />
              </th>
              <th pSortableColumn="itemName">
                {{ 'stockOverview.columnItemName' | translate }}<p-sort-icon field="itemName" />
              </th>
              <th pSortableColumn="warehouseCode">
                {{ 'common.warehouse' | translate }}<p-sort-icon field="warehouseCode" />
              </th>
              <th class="inventory-numeric" pSortableColumn="quantityOnHand">
                {{ 'stockOverview.columnOnHand' | translate }}<p-sort-icon field="quantityOnHand" />
              </th>
              <th></th>
            </tr>
          </ng-template>
          <ng-template #body let-line>
            <tr>
              <td class="stock-overview__code">{{ line.stockCode }}</td>
              <td>{{ line.itemName | localizedName: line.itemArabicName }}</td>
              <td>{{ line.warehouseCode }} — {{ line.warehouseName | localizedName: line.warehouseArabicName }}</td>
              <td class="inventory-numeric">{{ line.quantityOnHand }}</td>
              <td class="inventory-numeric">
                <p-button
                  type="button"
                  severity="secondary"
                  [text]="true"
                  size="small"
                  icon="pi pi-sliders-h"
                  [ariaLabel]="('adjustStockDrawer.title' | translate) + ': ' + line.itemName"
                  (onClick)="openAdjust(line)"
                />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5">
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-chart-bar" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'stockOverview.emptyTitle' | translate }}</p>
                  <p class="inventory-empty__subtitle">
                    {{ 'stockOverview.emptySubtitle' | translate }}
                  </p>
                </div>
              </td>
            </tr>
          </ng-template>
          <ng-template #caption>
            <div class="stock-overview__caption">
              <!-- Filtering happens on the server, so the table quietly swaps its whole contents.
                   aria-live is what tells a screen-reader user that anything happened at all. -->
              <p class="stock-overview__result-count" aria-live="polite">
                @if (loading()) {
                  &nbsp;
                } @else if (rows().length === 0) {
                  {{ 'common.resultCountNone' | translate }}
                } @else if (rows().length === 1) {
                  {{ 'common.resultCountOne' | translate }}
                } @else {
                  {{ 'common.resultCount' | translate: { count: rows().length } }}
                }
              </p>
              <p class="stock-overview__sort-note">{{ 'common.sortWithinLoaded' | translate }}</p>
            </div>
          </ng-template>
        </p-table>
      </div>
    </his-inventory-page>

    <his-inventory-adjust-stock-drawer
      [(visible)]="adjustDrawerOpen"
      [item]="adjustTarget()"
      [warehouses]="adjustWarehouses()"
      (posted)="onAdjustmentPosted()"
    />
  `,
  styleUrl: './stock-overview.page.scss',
})
export class StockOverviewPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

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
   * The rows as the table reads them: every line plus the composed identifier.
   *
   * Projected rather than rendered through the pipe so the column is genuinely sortable. A header
   * that sorts by something other than what the cell shows is worse than one that does not sort at
   * all, and `pSortableColumn` needs a field on the row to sort by.
   */
  protected readonly rows = computed(() =>
    this.lines().map((line) => ({ ...line, stockCode: composeStockCode(line.warehouseCode, line.itemCode) })),
  );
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

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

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
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.load();
  }

  protected onShowZeroChange(showZero: boolean): void {
    this.excludeZeroBalance.set(!showZero);
    this.load();
  }

  protected openAdjust(line: StockOverviewLine): void {
    this.adjustTarget.set({ id: line.itemId, code: line.itemCode, name: line.itemName });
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
