import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ShortageSeverity, WarehouseShortageLine } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { SupplierScorecard } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    FormsModule,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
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

      <div class="warehouse-shortages">
        <header class="warehouse-shortages__header">
          <div>
            <h1>{{ 'nav.warehouseShortages' | translate }}</h1>
            <p class="warehouse-shortages__subtitle">
              {{ 'warehouseShortages.subtitle' | translate }}
            </p>
          </div>
          <p-button severity="secondary" [outlined]="true" [label]="'warehouseShortages.setReorderPoints' | translate" routerLink="/items" />
        </header>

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

        <div class="warehouse-shortages__filters">
          <p-iconfield class="warehouse-shortages__search">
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

        <div class="warehouse-shortages__card">
          <p-table [value]="report()?.lines ?? []" [loading]="loading()" dataKey="itemId" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'warehouseShortages.severity' | translate }}</th>
                <th class="warehouse-shortages__qty-col">{{ 'warehouseShortages.onHandOverMin' | translate }}</th>
                <th>{{ 'warehouseShortages.stockFill' | translate }}</th>
                <th>{{ 'warehouseShortages.suggestedSupplier' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <span class="warehouse-shortages__code">{{ line.itemCode }}</span>
                  <span class="warehouse-shortages__item-name">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                </td>
                <td>{{ line.warehouseCode }} — {{ line.warehouseName | localizedName: line.warehouseArabicName }}</td>
                <td><p-tag [severity]="severity(line.severity)" [value]="severityLabel(line.severity)" /></td>
                <td class="warehouse-shortages__qty-col">{{ line.quantityOnHand }} / {{ line.minQuantity }}</td>
                <td>
                  <div class="warehouse-shortages__fill-track">
                    <div
                      class="warehouse-shortages__fill-bar"
                      [class.warehouse-shortages__fill-bar--critical]="line.severity === 'Critical'"
                      [style.width.%]="fillPercent(line)"
                    ></div>
                  </div>
                </td>
                <td>
                  @if (line.suggestedSuppliers.length > 0) {
                    <span class="warehouse-shortages__supplier-chip">
                      <i class="pi pi-star-fill" aria-hidden="true"></i>
                      {{ line.suggestedSuppliers[0].supplierName | localizedName: line.suggestedSuppliers[0].supplierArabicName }}
                    </span>
                    @if (scorecardFor(line.suggestedSuppliers[0].supplierId); as scorecard) {
                      @if (scorecard.fulfillmentCompleteness.hasSufficientData) {
                        <p-tag
                          class="warehouse-shortages__supplier-score"
                          [severity]="scorecard.fulfillmentCompleteness.fulfillmentPercent! >= 90 ? 'success' : 'warn'"
                          [value]="fulfillmentLabel(scorecard.fulfillmentCompleteness.fulfillmentPercent)"
                        />
                      }
                    }
                    <span class="warehouse-shortages__supplier-meta">
                      {{ 'warehouseShortages.lastOrdered' | translate }} {{ line.suggestedSuppliers[0].lastOrderedAt | date: 'mediumDate' }}
                    </span>
                  } @else {
                    <span class="warehouse-shortages__no-supplier">{{ 'warehouseShortages.noPurchaseHistory' | translate }}</span>
                  }
                </td>
                <td>
                  @if (line.suggestedSuppliers.length > 0) {
                    <p-button
                      severity="secondary"
                      [outlined]="true"
                      size="small"
                      icon="pi pi-shopping-cart"
                      [label]="'warehouseShortages.reorder' | translate"
                      (onClick)="reorder(line)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'warehouseShortages.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">
                      {{ 'warehouseShortages.emptySubtitle' | translate }}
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
  styleUrl: './warehouse-shortages.page.scss',
})
export class WarehouseShortagesPage {
  private readonly ledgerService = inject(LedgerService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly supplierService = inject(SupplierService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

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

  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.warehouseService.list().subscribe((warehouses: Warehouse[]) => {
      this.warehouseOptions.set([
        { label: this.translate.instant('stockOverview.allWarehouses'), value: null },
        ...warehouses.map((w) => ({ label: `${w.code} — ${w.name}`, value: w.id })),
      ]);
    });

    // Ranking scorecards are cheap to compute in one pass server-side (see SupplierScorecardCalculator);
    // loading them once here lets each shortage row's suggested-supplier chip show a fulfillment badge
    // without an extra round trip per row.
    this.supplierService.listScorecards().subscribe((scorecards) => {
      this.scorecardsById.set(new Map(scorecards.map((s) => [s.supplierId, s])));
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
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(), 300);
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
