import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { StockValuationReport } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

@Component({
  selector: 'his-inventory-stock-valuation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    InventoryNavComponent,
    DecimalPipe,
    FormsModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="stock-valuation">
        <header class="stock-valuation__header">
          <div>
            <h1>{{ 'stockValuation.title' | translate }}</h1>
            <p class="stock-valuation__subtitle">
              {{ 'stockValuation.subtitle' | translate }}
            </p>
          </div>
        </header>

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

        <div class="stock-valuation__filters">
          <p-iconfield class="stock-valuation__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'stockValuation.searchPlaceholder' | translate"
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
        </div>

        <div class="stock-valuation__card">
          <p-table [value]="report()?.lines ?? []" [loading]="loading()" dataKey="itemId" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th class="stock-valuation__qty-col">{{ 'stockOverview.columnOnHand' | translate }}</th>
                <th class="stock-valuation__qty-col">{{ 'stockValuation.unitCost' | translate }}</th>
                <th>{{ 'stockValuation.costBasis' | translate }}</th>
                <th class="stock-valuation__qty-col">{{ 'stockValuation.estimatedValue' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <span class="stock-valuation__code">{{ line.itemCode }}</span>
                  <span class="stock-valuation__item-name">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                </td>
                <td>{{ line.warehouseCode }} — {{ line.warehouseName | localizedName: line.warehouseArabicName }}</td>
                <td class="stock-valuation__qty-col">{{ line.quantityOnHand }}</td>
                <td class="stock-valuation__qty-col">
                  @if (line.hasKnownCost) {
                    {{ line.unitCost | number: '1.2-2' }}
                  } @else {
                    <p-tag severity="warn" [value]="'stockValuation.unknown' | translate" />
                  }
                </td>
                <td>
                  @if (line.costMethod === 'WeightedAverage') {
                    <p-tag severity="success" [value]="'stockValuation.basisWeightedAverage' | translate" />
                  } @else if (line.costMethod === 'ReceiptCost') {
                    <p-tag severity="info" [value]="'stockValuation.basisLastReceipt' | translate" />
                  } @else {
                    <span class="stock-valuation__unknown">—</span>
                  }
                </td>
                <td class="stock-valuation__qty-col">
                  @if (line.hasKnownCost) {
                    {{ line.estimatedValue | number: '1.2-2' }}
                  } @else {
                    <span class="stock-valuation__unknown">—</span>
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'stockValuation.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'stockValuation.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </div>
    </gl-app-shell-layout>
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
