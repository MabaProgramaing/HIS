import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  DataTableCellDirective, DataTableComponent, DataTableFiltersDirective, LocalizedNamePipe, StockCodePipe,
  ToastService, localDateKey, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ShortageSeverity, WarehouseShortageLine } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { SupplierScorecard } from '../supplier-scorecards/scorecard.models';
import { ScorecardService } from '../supplier-scorecards/scorecard.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

const SEVERITY_SEVERITY: Record<ShortageSeverity, 'danger' | 'warn' | 'info' | 'secondary'> = {
  Critical: 'danger',
  High: 'danger',
  Medium: 'warn',
  Low: 'info',
};

@Component({
  selector: 'his-inventory-warehouse-shortages-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    DatePipe,
    FormsModule,
    ButtonModule,
    SelectModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
    StockCodePipe,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
  ],
  template: `
    <his-inventory-page [title]="'nav.warehouseShortages' | translate"
      [subtitle]="'warehouseShortages.subtitle' | translate"
    >
      <p-button
          actions severity="secondary" [outlined]="true" [label]="'warehouseShortages.setReorderPoints' | translate" routerLink="/items" />

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-circle" aria-hidden="true"></i></span>
              {{ 'warehouseShortages.critical' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.criticalCount ?? 0 }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
              {{ 'warehouseShortages.high' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.highCount ?? 0 }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list" aria-hidden="true"></i></span>
              {{ 'warehouseShortages.totalShortages' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.totalRows ?? 0 }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
              {{ 'warehouseShortages.totalShortageQty' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.totalShortageQuantity ?? 0 }}</span>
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
          (clearFilters)="onWarehouseChange(null)"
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
          </ng-template>
          <ng-template glCell="item" let-line>
            <span class="warehouse-shortages__code">{{ line.warehouseCode | glStockCode: line.itemCode }}</span>
            <span class="warehouse-shortages__item-name">{{ line.itemName | localizedName: line.itemArabicName }}</span>
          </ng-template>
          <ng-template glCell="severity" let-line>
            <p-tag [severity]="severity(line.severity)" [value]="severityLabel(line.severity)" />
          </ng-template>
          <ng-template glCell="stockFill" let-line>
            <div class="warehouse-shortages__fill-track">
              <div
                class="warehouse-shortages__fill-bar"
                [class.warehouse-shortages__fill-bar--critical]="line.severity === 'Critical'"
                [style.width.%]="fillPercent(line)"
              ></div>
            </div>
          </ng-template>
          <ng-template glCell="suggestedSupplier" let-line>
            @if (line.suggestedSuppliers.length > 0) {
              <span class="warehouse-shortages__supplier-chip">
                <i class="pi pi-star-fill" aria-hidden="true"></i>
                {{ line.suggestedSuppliers[0].supplierName | localizedName: line.suggestedSuppliers[0].supplierArabicName }}
              </span>
              @if (scorecardFor(line.suggestedSuppliers[0].supplierId); as scorecard) {
                @if (scorecard.fillRatePercent !== null) {
                  <p-tag
                    class="warehouse-shortages__supplier-score"
                    [severity]="scorecard.fillRatePercent >= 90 ? 'success' : 'warn'"
                    [value]="fulfillmentLabel(scorecard.fillRatePercent)"
                  />
                }
              }
              <span class="warehouse-shortages__supplier-meta">
                {{ 'warehouseShortages.lastOrdered' | translate }} {{ line.suggestedSuppliers[0].lastOrderedAt | date: 'mediumDate' }}
              </span>
            } @else {
              <span class="warehouse-shortages__no-supplier">{{ 'warehouseShortages.noPurchaseHistory' | translate }}</span>
            }
          </ng-template>
        </gl-data-table>
      </his-inventory-page>
  `,
  styleUrl: './warehouse-shortages.page.scss',
  // LocalizedNamePipe is also used from the `columns()` cell callback (not just the template).
  providers: [LocalizedNamePipe],
})
export class WarehouseShortagesPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly scorecardService = inject(ScorecardService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly localizedName = inject(LocalizedNamePipe);

  protected readonly report = signal<{
    summary: { totalRows: number; criticalCount: number; highCount: number; totalShortageQuantity: number };
    lines: WarehouseShortageLine[];
  } | null>(null);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([
    { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
  ]);

  private readonly scorecardsById = signal<Map<string, SupplierScorecard>>(new Map());

  private readonly severityLabelKeyByValue: Record<ShortageSeverity, string> = {
    Critical: 'warehouseShortages.severityCritical',
    High: 'warehouseShortages.severityHigh',
    Medium: 'warehouseShortages.severityMedium',
    Low: 'warehouseShortages.severityLow',
  };

  protected readonly activeFilterSummary = computed(() => {
    const id = this.warehouseId();
    if (!id) return [];
    return [this.warehouseOptions().find((option) => option.value === id)?.label ?? ''];
  });

  protected readonly columns = computed<DataTableColumn<WarehouseShortageLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      {
        key: 'warehouse',
        header: this.translate.instant('common.warehouse'),
        cell: (row) => `${row.warehouseCode} — ${this.localizedName.transform(row.warehouseName, row.warehouseArabicName)}`,
      },
      { key: 'severity', header: this.translate.instant('warehouseShortages.severity'), exportable: false },
      {
        key: 'onHandOverMin',
        header: this.translate.instant('warehouseShortages.onHandOverMin'),
        cell: (row) => `${row.quantityOnHand} / ${row.minQuantity}`,
      },
      { key: 'stockFill', header: this.translate.instant('warehouseShortages.stockFill'), exportable: false },
      { key: 'suggestedSupplier', header: this.translate.instant('warehouseShortages.suggestedSupplier'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<WarehouseShortageLine>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-shopping-cart',
        label: this.translate.instant('warehouseShortages.reorder'),
        visible: (row) => row.suggestedSuppliers.length > 0,
        onClick: (row) => this.reorder(row),
      },
    ];
  });

  constructor() {
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
        ...warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
    });

    // One scorecard report over the trailing year, loaded once, lets each shortage row's suggested-supplier
    // chip show the fill rate without a round trip per row. The badge is a courtesy: a reader without the
    // scorecard permission simply sees no badge.
    const periodEnd = localDateKey();
    const start = new Date(periodEnd);
    start.setFullYear(start.getFullYear() - 1);
    this.scorecardService
      .get({ periodStart: localDateKey(start), periodEnd })
      .subscribe({
        next: (report) => this.scorecardsById.set(new Map(report.scorecards.map((s) => [s.supplierId, s]))),
        error: () => undefined,
      });

    this.load();
  }

  protected reorder(line: WarehouseShortageLine): void {
    const primarySupplier = line.suggestedSuppliers.find((s) => s.isPrimary) ?? line.suggestedSuppliers[0];

    if (!primarySupplier) {
      return;
    }

    this.router.navigate(['/purchase-orders/new'], {
      queryParams: {
        supplierId: primarySupplier.supplierId,
        warehouseId: line.warehouseId,
        itemId: line.itemId,
        quantity: line.shortageQuantity,
      },
    });
  }

  protected scorecardFor(supplierId: string): SupplierScorecard | undefined {
    return this.scorecardsById().get(supplierId);
  }

  protected severity(value: ShortageSeverity): 'danger' | 'warn' | 'info' | 'secondary' {
    return SEVERITY_SEVERITY[value];
  }

  protected severityLabel(value: ShortageSeverity): string {
    return this.translate.instant(this.severityLabelKeyByValue[value]);
  }

  protected fulfillmentLabel(fulfillmentPercent: number | null): string {
    const rounded = fulfillmentPercent !== null ? Math.round(fulfillmentPercent) : 0;
    return `${rounded}% ${this.translate.instant('warehouseShortages.fulfilled')}`;
  }

  protected fillPercent(line: WarehouseShortageLine): number {
    if (line.minQuantity <= 0) {
      return 0;
    }

    return Math.max(0, Math.min(100, (line.quantityOnHand / line.minQuantity) * 100));
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    this.load();
  }

  protected onWarehouseChange(warehouseId: string | null): void {
    this.warehouseId.set(warehouseId);
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.ledgerService.getWarehouseShortages(this.warehouseId(), this.search() || null).subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('warehouseShortages.loadError'));
        this.loading.set(false);
      },
    });
  }
}
