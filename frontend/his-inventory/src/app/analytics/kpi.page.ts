import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { InventoryKpi, InventoryKpiReport } from './kpi.models';
import { KpiService } from './kpi.service';

@Component({
  selector: 'his-inventory-kpi-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DecimalPipe,
    ButtonModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="kpis">
        <header class="kpis__header">
          <div>
            <h1>{{ 'nav.analytics' | translate }}</h1>
            <p class="kpis__subtitle">{{ 'analytics.subtitle' | translate }}</p>
          </div>
        </header>

        <form [formGroup]="filterForm" (ngSubmit)="load()" class="kpis__filters">
          <label class="inventory-field" for="kpi-from">
            {{ 'consignment.effectiveFrom' | translate }}
            <input id="kpi-from" pInputText type="date" formControlName="periodStart" />
          </label>

          <label class="inventory-field" for="kpi-to">
            {{ 'consignment.effectiveTo' | translate }}
            <input id="kpi-to" pInputText type="date" formControlName="periodEnd" />
          </label>

          <label class="inventory-field" for="kpi-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="kpi-warehouse"
              formControlName="warehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'analytics.allWarehouses' | translate"
            />
          </label>

          <p-button type="submit" [loading]="loading()" [label]="'scorecards.run' | translate" />
        </form>

        <p-message severity="info" [closable]="false">
          {{ 'analytics.basisHint' | translate }}
        </p-message>

        @if (report(); as data) {
          <div class="kpis__grid">
            @for (kpi of data.kpis; track kpi.key) {
              <div class="kpis__tile">
                <span class="kpis__tile-label">{{ 'analytics.kpi.' + kpi.key | translate }}</span>
                <span class="kpis__tile-value">
                  @if (kpi.value !== null) {
                    {{ kpi.value | number: '1.0-2' }}<span class="kpis__tile-unit">{{ unitLabel(kpi) }}</span>
                  } @else {
                    <span class="kpis__unmeasured">{{ 'analytics.unmeasured' | translate }}</span>
                  }
                </span>
                <span class="kpis__tile-basis">{{ basis(kpi) }}</span>
              </div>
            }
          </div>

          <section class="kpis__section">
            <h2>{{ 'analytics.writeOffs' | translate }}</h2>
            <p class="kpis__section-hint">{{ 'analytics.writeOffsHint' | translate }}</p>

            <div class="kpis__card">
              <p-table [value]="data.topExpiryWriteOffs" dataKey="itemId" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.item' | translate }}</th>
                    <th>{{ 'common.quantity' | translate }}</th>
                    <th>{{ 'consignment.value' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                    <td>{{ row.quantityWrittenOff | number: '1.0-2' }}</td>
                    <td>{{ row.estimatedValue !== null ? (row.estimatedValue | number: '1.2-2') : '—' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="3">
                      <div class="inventory-empty">
                        <p class="inventory-empty__title">{{ 'analytics.noWriteOffs' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>
          </section>

          <section class="kpis__section">
            <h2>{{ 'analytics.slowMoving' | translate }}</h2>
            <p class="kpis__section-hint">{{ 'analytics.slowMovingHint' | translate }}</p>

            <div class="kpis__card">
              <p-table [value]="data.slowMovingItems" dataKey="itemId" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.item' | translate }}</th>
                    <th>{{ 'replenishment.onHand' | translate }}</th>
                    <th>{{ 'analytics.issuedInPeriod' | translate }}</th>
                    <th>{{ 'analytics.daysOfStock' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr [class.kpis__row--stagnant]="row.daysOfStock === null">
                    <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                    <td>{{ row.quantityOnHand | number: '1.0-2' }}</td>
                    <td>{{ row.quantityIssuedInPeriod | number: '1.0-2' }}</td>
                    <td>
                      @if (row.daysOfStock !== null) {
                        {{ row.daysOfStock | number: '1.0-1' }}
                      } @else {
                        <span class="kpis__stagnant">{{ 'analytics.neverIssued' | translate }}</span>
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="4">
                      <div class="inventory-empty">
                        <span class="inventory-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
                        <p class="inventory-empty__title">{{ 'analytics.noStock' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './kpi.page.scss',
})
export class KpiPage {
  private readonly kpiService = inject(KpiService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly report = signal<InventoryKpiReport | null>(null);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly loading = signal(false);

  protected readonly filterForm = this.formBuilder.nonNullable.group({
    periodStart: [this.oneYearAgo(), [Validators.required]],
    periodEnd: [new Date().toISOString().slice(0, 10), [Validators.required]],
    warehouseId: [''],
  });

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  constructor() {
    this.load();
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected unitLabel(kpi: InventoryKpi): string {
    if (kpi.unit === '%') {
      return '%';
    }

    if (kpi.unit === 'x') {
      return '×';
    }

    return kpi.unit === 'value' ? '' : ` ${this.translate.instant('analytics.unit.' + kpi.unit)}`;
  }

  /** The basis behind the ratio, so a percentage is never read without knowing what it is over. */
  protected basis(kpi: InventoryKpi): string {
    if (kpi.numerator === null || kpi.denominator === null) {
      return '';
    }

    return this.translate.instant('analytics.basis', {
      numerator: this.round(kpi.numerator),
      denominator: this.round(kpi.denominator),
    });
  }

  protected load(): void {
    if (this.filterForm.invalid) {
      return;
    }

    const value = this.filterForm.getRawValue();
    this.loading.set(true);

    this.kpiService
      .get({
        periodStart: value.periodStart,
        periodEnd: value.periodEnd,
        warehouseId: value.warehouseId || null,
      })
      .subscribe({
        next: (data) => {
          this.report.set(data);
          this.loading.set(false);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('analytics.loadError'));
          this.loading.set(false);
        },
      });
  }

  private round(value: number): string {
    return Number.isInteger(value) ? String(value) : value.toFixed(1);
  }

  private oneYearAgo(): string {
    const date = new Date();
    date.setFullYear(date.getFullYear() - 1);
    return date.toISOString().slice(0, 10);
  }
}
