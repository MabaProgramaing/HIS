import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ExpiringStockLine, ExpiringStockReport } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

const WITHIN_DAYS_OPTIONS = [
  { label: 'Next 30 days', value: 30 },
  { label: 'Next 60 days', value: 60 },
  { label: 'Next 90 days', value: 90 },
  { label: 'Next 180 days', value: 180 },
];

@Component({
  selector: 'his-inventory-expiring-stock-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    InventoryNavComponent,
    DatePipe,
    FormsModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="expiring-stock">
        <header class="expiring-stock__header">
          <div>
            <h1>Expiring Stock</h1>
            <p class="expiring-stock__subtitle">
              Lots with a recorded expiry date that fall within the selected window and still carry on-hand
              stock. Only items with lot or expiry tracking enabled ever appear here.
            </p>
          </div>
        </header>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-circle" aria-hidden="true"></i></span>
              Expiring Lots
            </span>
            <span class="inventory-kpi-card__value">{{ report()?.totalRows ?? 0 }}</span>
          </div>
        </div>

        <div class="expiring-stock__filters">
          <p-iconfield class="expiring-stock__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              placeholder="Search by item, code, or lot number..."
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

          <p-select
            [options]="withinDaysOptions"
            optionLabel="label"
            optionValue="value"
            [ngModel]="withinDays()"
            (ngModelChange)="onWithinDaysChange($event)"
          />
        </div>

        <div class="expiring-stock__card">
          <p-table [value]="report()?.lines ?? []" [loading]="loading()" dataKey="lotNumber" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Item</th>
                <th>Warehouse</th>
                <th>Lot Number</th>
                <th>Expiry Date</th>
                <th>Days Left</th>
                <th class="expiring-stock__qty-col">On Hand</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <span class="expiring-stock__code">{{ line.itemCode }}</span>
                  <span class="expiring-stock__item-name">{{ line.itemName }}</span>
                </td>
                <td>{{ line.warehouseCode }} — {{ line.warehouseName }}</td>
                <td>{{ line.lotNumber || '—' }}</td>
                <td>{{ line.expiryDate | date: 'mediumDate' }}</td>
                <td>
                  <p-tag [severity]="daysLeftSeverity(line)" [value]="daysLeftLabel(line)" />
                </td>
                <td class="expiring-stock__qty-col">{{ line.quantityOnHand }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No lots expiring in this window</p>
                    <p class="inventory-empty__subtitle">
                      Widen the window or check a different warehouse. Only lots with a recorded expiry date and
                      positive on-hand stock are ever reported here.
                    </p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './expiring-stock.page.scss',
})
export class ExpiringStockPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);

  protected readonly withinDaysOptions = WITHIN_DAYS_OPTIONS;

  protected readonly report = signal<ExpiringStockReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly withinDays = signal(90);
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

  protected daysLeftLabel(line: ExpiringStockLine): string {
    if (line.daysUntilExpiry < 0) {
      return `Expired ${Math.abs(line.daysUntilExpiry)}d ago`;
    }

    return `${line.daysUntilExpiry}d left`;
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
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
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
        this.toastService.error('Failed to load expiring stock.');
        this.loading.set(false);
      },
    });
  }
}
