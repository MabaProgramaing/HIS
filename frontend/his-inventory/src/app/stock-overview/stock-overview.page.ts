import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { StockOverviewLine } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';

@Component({
  selector: 'his-inventory-stock-overview-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    FormsModule,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="stock-overview">
        <header class="stock-overview__header">
          <h1>Stock Overview</h1>
          <p-button severity="secondary" [outlined]="true" label="Post / Reverse Transaction" routerLink="/ledger" />
        </header>

        <div class="stock-overview__filters">
          <p-iconfield class="stock-overview__search">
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

          <label class="stock-overview__toggle" for="stock-overview-show-zero">
            <p-checkbox
              inputId="stock-overview-show-zero"
              [ngModel]="!excludeZeroBalance()"
              (ngModelChange)="onShowZeroChange($event)"
              [binary]="true"
            />
            Show zero balances
          </label>
        </div>

        <p-table [value]="lines()" [loading]="loading()" dataKey="itemId" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Item Code</th>
              <th>Item Name</th>
              <th>Warehouse</th>
              <th class="stock-overview__qty-col">On Hand</th>
            </tr>
          </ng-template>
          <ng-template #body let-line>
            <tr>
              <td class="stock-overview__code">{{ line.itemCode }}</td>
              <td>{{ line.itemName }}</td>
              <td>{{ line.warehouseCode }} — {{ line.warehouseName }}</td>
              <td class="stock-overview__qty-col">{{ line.quantityOnHand }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="4">
                <div class="stock-overview__empty">
                  <i class="pi pi-chart-bar stock-overview__empty-icon" aria-hidden="true"></i>
                  <p class="stock-overview__empty-title">No stock found</p>
                  <p class="stock-overview__empty-subtitle">
                    Post inventory transactions on the Ledger page to see balances here.
                  </p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './stock-overview.page.scss',
})
export class StockOverviewPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);

  protected readonly lines = signal<StockOverviewLine[]>([]);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly excludeZeroBalance = signal(true);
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

  protected onShowZeroChange(showZero: boolean): void {
    this.excludeZeroBalance.set(!showZero);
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
        this.toastService.error('Failed to load stock overview.');
        this.loading.set(false);
      },
    });
  }
}
