import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="stock-valuation">
        <header class="stock-valuation__header">
          <div>
            <h1>Stock Valuation</h1>
            <p class="stock-valuation__subtitle">
              Estimated value of on-hand stock, by item and warehouse.
            </p>
          </div>
        </header>

        <p-message severity="warn" [closable]="false" styleClass="stock-valuation__disclaimer">
          <strong>Approximate valuation.</strong>
          {{ report()?.approximationNote ?? 'Estimated using each item\\'s last known unit cost x current on-hand quantity. This is not true FIFO or weighted-average costing.' }}
        </p-message>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              Estimated Total Value
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.totalEstimatedValue ?? 0 | number: '1.2-2' }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-list" aria-hidden="true"></i></span>
              Stocked Lines
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.totalRows ?? 0 }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-question-circle" aria-hidden="true"></i></span>
              Unknown Cost
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.summary?.rowsWithUnknownCost ?? 0 }}</span>
          </div>
        </div>

        <div class="stock-valuation__filters">
          <p-iconfield class="stock-valuation__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              placeholder="Search by item code or name..."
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
            placeholder="All warehouses"
          />
        </div>

        <div class="stock-valuation__card">
          <p-table [value]="report()?.lines ?? []" [loading]="loading()" dataKey="itemId" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Item</th>
                <th>Warehouse</th>
                <th class="stock-valuation__qty-col">On Hand</th>
                <th class="stock-valuation__qty-col">Unit Cost</th>
                <th class="stock-valuation__qty-col">Estimated Value</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <span class="stock-valuation__code">{{ line.itemCode }}</span>
                  <span class="stock-valuation__item-name">{{ line.itemName }}</span>
                </td>
                <td>{{ line.warehouseCode }} — {{ line.warehouseName }}</td>
                <td class="stock-valuation__qty-col">{{ line.quantityOnHand }}</td>
                <td class="stock-valuation__qty-col">
                  @if (line.hasKnownCost) {
                    {{ line.unitCost | number: '1.2-2' }}
                  } @else {
                    <p-tag severity="warn" value="Unknown" />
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
                <td colspan="5">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No stock on hand</p>
                    <p class="inventory-empty__subtitle">There is currently no stock to valuate for this filter.</p>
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

  protected readonly report = signal<StockValuationReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly warehouseOptions = signal<{ label: string; value: string | null }[]>([
    { label: 'All warehouses', value: null },
  ]);

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: 'All warehouses', value: null },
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
        this.toastService.error('Failed to load stock valuation.');
        this.loading.set(false);
      },
    });
  }
}
