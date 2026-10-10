import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizedNamePipe, StockCodePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    DatePipe,
    FormsModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
    StockCodePipe,
  ],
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

        <div class="expiring-stock__filters">
          <p-iconfield class="expiring-stock__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'expiringStock.searchPlaceholder' | translate"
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
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                <th>{{ 'expiringStock.daysLeft' | translate }}</th>
                <th class="inventory-numeric">{{ 'stockOverview.columnOnHand' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <span class="expiring-stock__code">{{ line.warehouseCode | glStockCode: line.itemCode }}</span>
                  <span class="expiring-stock__item-name">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                </td>
                <td>{{ line.warehouseCode }} — {{ line.warehouseName | localizedName: line.warehouseArabicName }}</td>
                <td class="inventory-identifier">{{ line.lotNumber || '—' }}</td>
                <td>{{ line.expiryDate | date: 'mediumDate' }}</td>
                <td>
                  <p-tag [severity]="daysLeftSeverity(line)" [value]="daysLeftLabel(line)" />
                </td>
                <td class="inventory-numeric">{{ line.quantityOnHand }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'expiringStock.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">
                      {{ 'expiringStock.emptySubtitle' | translate }}
                    </p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>
      </his-inventory-page>
  `,
  styleUrl: './expiring-stock.page.scss',
})
export class ExpiringStockPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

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

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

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
        this.toastService.error(this.translate.instant('expiringStock.loadError'));
        this.loading.set(false);
      },
    });
  }
}
