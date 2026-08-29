import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  ColdChainStatus,
  EXCURSION_STATUSES,
  ExcursionStatus,
  READING_SOURCES,
  TemperatureExcursion,
  TemperatureReading,
  TemperatureReadingSource,
} from './cold-chain.models';
import { ColdChainService } from './cold-chain.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const EXCURSION_SEVERITY: Record<ExcursionStatus, TagSeverity> = {
  Open: 'danger',
  UnderReview: 'warn',
  ResolvedStockUsable: 'success',
  ResolvedStockCompromised: 'danger',
};

@Component({
  selector: 'his-inventory-cold-chain-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="cold-chain">
        <header class="cold-chain__header">
          <div>
            <h1>{{ 'nav.coldChain' | translate }}</h1>
            <p class="cold-chain__subtitle">{{ 'coldChain.subtitle' | translate }}</p>
          </div>

          @if (permissionService.hasPermission('inventory:coldchain:record')) {
            <p-button [label]="'coldChain.recordReading' | translate" (onClick)="openRecord()" />
          }
        </header>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--danger">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
              {{ 'coldChain.kpiFailing' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ failingCount() }}</span>
          </div>

          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-question-circle" aria-hidden="true"></i></span>
              {{ 'coldChain.kpiNeverRead' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ unreadCount() }}</span>
          </div>

          <div class="inventory-kpi-card inventory-kpi-card--success">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
              {{ 'coldChain.kpiInRange' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ inRangeCount() }}</span>
          </div>
        </div>



        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="status">{{ 'coldChain.status' | translate }}</p-tab>
            <p-tab value="excursions">{{ 'coldChain.excursions' | translate }}</p-tab>
            <p-tab value="readings">{{ 'coldChain.readings' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="status">
              <p class="cold-chain__hint">{{ 'coldChain.statusHint' | translate }}</p>

              <div class="cold-chain__card">
                <p-table [value]="status()" [loading]="loading()" dataKey="locationId" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'coldChain.location' | translate }}</th>
                      <th>{{ 'common.warehouse' | translate }}</th>
                      <th>{{ 'coldChain.allowedRange' | translate }}</th>
                      <th>{{ 'coldChain.latest' | translate }}</th>
                      <th>{{ 'coldChain.lastRead' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr [class.cold-chain__row--alert]="row.isCurrentlyOutOfRange || row.hasNeverBeenRead">
                      <td>
                        <strong>{{ row.locationCode }}</strong>
                        <span class="cold-chain__location-name">{{ row.locationName }}</span>
                      </td>
                      <td>{{ row.warehouseName }}</td>
                      <td>{{ formatRange(row) }}</td>
                      <td>
                        {{
                          row.latestTemperatureCelsius !== null
                            ? (row.latestTemperatureCelsius | number: '1.1-1') + ' °C'
                            : '—'
                        }}
                      </td>
                      <td>{{ row.latestReadingAt ? (row.latestReadingAt | date: 'short') : '—' }}</td>
                      <td>
                        @if (row.hasNeverBeenRead) {
                          <p-tag severity="warn" [value]="'coldChain.neverReadTag' | translate" />
                        } @else if (row.isCurrentlyOutOfRange) {
                          <p-tag severity="danger" [value]="'coldChain.outOfRange' | translate" />
                        } @else {
                          <p-tag severity="success" [value]="'coldChain.inRange' | translate" />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <span class="inventory-empty__icon"><i class="pi pi-sun" aria-hidden="true"></i></span>
                          <p class="inventory-empty__title">{{ 'coldChain.noLocations' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'coldChain.noLocationsSubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <p-tabpanel value="excursions">
              <div class="cold-chain__filters">
                <p-select
                  [ngModel]="excursionStatusFilter()"
                  (ngModelChange)="onExcursionStatusChange($event)"
                  [options]="excursionStatusOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'common.status' | translate"
                />
              </div>

              <div class="cold-chain__card">
                <p-table [value]="excursions()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                      <th>{{ 'coldChain.location' | translate }}</th>
                      <th>{{ 'coldChain.peak' | translate }}</th>
                      <th>{{ 'coldChain.duration' | translate }}</th>
                      <th>{{ 'coldChain.readingCount' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr [class.cold-chain__row--alert]="row.isOngoing">
                      <td>{{ row.number }}</td>
                      <td>{{ row.locationCode ?? row.warehouseName }}</td>
                      <td>{{ row.peakTemperatureCelsius | number: '1.1-1' }} °C</td>
                      <td>
                        @if (row.isOngoing) {
                          <span class="cold-chain__ongoing">{{ 'coldChain.ongoing' | translate }}</span>
                        } @else {
                          {{ formatDuration(row.durationMinutes) }}
                        }
                      </td>
                      <td>{{ row.readingCount }}</td>
                      <td>
                        <p-tag
                          [severity]="excursionSeverity(row.status)"
                          [value]="'coldChain.excursionStatusValue.' + row.status | translate"
                        />
                      </td>
                      <td class="cold-chain__row-actions">
                        @if (
                          !row.isOngoing &&
                          (row.status === 'Open' || row.status === 'UnderReview') &&
                          permissionService.hasPermission('inventory:coldchain:review')
                        ) {
                          <p-button [text]="true" [label]="'coldChain.review' | translate" (onClick)="openReview(row)" />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="7">
                        <div class="inventory-empty">
                          <p class="inventory-empty__title">{{ 'coldChain.noExcursions' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>

            <p-tabpanel value="readings">
              <div class="cold-chain__filters">
                <label class="cold-chain__checkbox" for="excursions-only">
                  <p-checkbox
                    inputId="excursions-only"
                    [ngModel]="excursionsOnly()"
                    (ngModelChange)="onExcursionsOnlyChange($event)"
                    [binary]="true"
                  />
                  {{ 'coldChain.excursionsOnly' | translate }}
                </label>
              </div>

              <div class="cold-chain__card">
                <p-table [value]="readings()" dataKey="id" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'coldChain.readAt' | translate }}</th>
                      <th>{{ 'coldChain.location' | translate }}</th>
                      <th>{{ 'coldChain.temperature' | translate }}</th>
                      <th>{{ 'coldChain.allowedRange' | translate }}</th>
                      <th>{{ 'coldChain.source' | translate }}</th>
                      <th>{{ 'coldChain.device' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr [class.cold-chain__row--alert]="row.isExcursion">
                      <td>{{ row.readingAt | date: 'short' }}</td>
                      <td>{{ row.locationCode ?? row.warehouseName }}</td>
                      <td>
                        {{ row.temperatureCelsius | number: '1.1-1' }} °C
                        @if (row.isExcursion) {
                          <p-tag
                            severity="danger"
                            [value]="'coldChain.byDegrees' | translate: { degrees: row.deviationCelsius }"
                          />
                        }
                      </td>
                      <td>{{ formatRange(row) }}</td>
                      <td>{{ 'coldChain.sourceValue.' + row.source | translate }}</td>
                      <td>{{ row.deviceReference ?? '—' }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6">
                        <div class="inventory-empty">
                          <p class="inventory-empty__title">{{ 'coldChain.noReadings' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>

      <p-dialog
        [visible]="recordOpen()"
        (visibleChange)="onRecordVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'coldChain.recordReading' | translate"
      >
        <form [formGroup]="readingForm" (ngSubmit)="submitReading()" class="cold-chain__form">
          <label class="cold-chain__field" for="cc-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="cc-warehouse"
              formControlName="warehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="cold-chain__field" for="cc-location">
            {{ 'coldChain.location' | translate }}
            <p-select
              inputId="cc-location"
              formControlName="locationId"
              [options]="locationOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
            />
          </label>

          <label class="cold-chain__field" for="cc-temp">
            {{ 'coldChain.temperature' | translate }}
            <input id="cc-temp" pInputText type="number" step="0.1" formControlName="temperatureCelsius" />
          </label>

          <label class="cold-chain__field" for="cc-source">
            {{ 'coldChain.source' | translate }}
            <p-select
              inputId="cc-source"
              formControlName="source"
              [options]="sourceOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="cold-chain__field" for="cc-notes">
            {{ 'replenishment.notes' | translate }}
            <input id="cc-notes" pInputText formControlName="notes" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'coldChain.recordHint' | translate }}
          </p-message>

          <div class="cold-chain__dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeRecord()"
            />
            <p-button type="submit" [disabled]="readingForm.invalid" [label]="'common.save' | translate" />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="reviewFor() !== null"
        (visibleChange)="onReviewVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'coldChain.reviewDialogTitle' | translate"
      >
        @if (reviewFor(); as excursion) {
          <form [formGroup]="reviewForm" (ngSubmit)="submitReview()" class="cold-chain__form">
            <p-message severity="warn" [closable]="false">
              {{
                'coldChain.reviewHint'
                  | translate: { peak: excursion.peakTemperatureCelsius, duration: formatDuration(excursion.durationMinutes) }
              }}
            </p-message>

            <label class="cold-chain__checkbox" for="cc-usable">
              <p-checkbox inputId="cc-usable" formControlName="stockIsUsable" [binary]="true" />
              {{ 'coldChain.stockIsUsable' | translate }}
            </label>

            <label class="cold-chain__field" for="cc-review-notes">
              {{ 'coldChain.reviewNotes' | translate }}
              <textarea id="cc-review-notes" pTextarea rows="4" formControlName="reviewNotes"></textarea>
            </label>

            <div class="cold-chain__dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeReview()"
              />
              <p-button type="submit" [disabled]="reviewForm.invalid" [label]="'coldChain.recordAssessment' | translate" />
            </div>
          </form>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './cold-chain.page.scss',
})
export class ColdChainPage {
  private readonly coldChainService = inject(ColdChainService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly status = signal<ColdChainStatus[]>([]);
  protected readonly excursions = signal<TemperatureExcursion[]>([]);
  protected readonly readings = signal<TemperatureReading[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly activeTab = signal<string>('status');
  protected readonly excursionStatusFilter = signal<ExcursionStatus | null>(null);
  protected readonly excursionsOnly = signal(false);
  protected readonly loading = signal(false);
  protected readonly recordOpen = signal(false);
  protected readonly reviewFor = signal<TemperatureExcursion | null>(null);

  protected readonly failingCount = computed(() => this.status().filter((s) => s.isCurrentlyOutOfRange).length);

  protected readonly unreadCount = computed(() => this.status().filter((s) => s.hasNeverBeenRead).length);


  /** Locations reading in range right now — the reassuring half of the same picture. */
  protected readonly inRangeCount = computed(
    () => this.status().filter((s) => !s.isCurrentlyOutOfRange && !s.hasNeverBeenRead).length,
  );

  protected readonly readingForm = this.formBuilder.nonNullable.group({
    warehouseId: ['', [Validators.required]],
    locationId: [''],
    temperatureCelsius: [null as number | null, [Validators.required]],
    source: ['Manual' as TemperatureReadingSource, [Validators.required]],
    notes: [''],
  });

  protected readonly reviewForm = this.formBuilder.nonNullable.group({
    stockIsUsable: [false],
    reviewNotes: ['', [Validators.required, Validators.minLength(10)]],
  });

  protected readonly sourceOptions = computed(() =>
    READING_SOURCES.map((value) => ({ value, label: this.translate.instant(`coldChain.sourceValue.${value}`) })),
  );

  protected readonly excursionStatusOptions = computed(() =>
    EXCURSION_STATUSES.map((value) => ({
      value,
      label: this.translate.instant(`coldChain.excursionStatusValue.${value}`),
    })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  /** Only monitored locations can take a reading that means anything. */
  protected readonly locationOptions = computed(() =>
    this.status().flatMap((s) =>
      s.locationId === null ? [] : [{ value: s.locationId, label: `${s.locationCode} — ${s.locationName}` }],
    ),
  );

  constructor() {
    this.loadStatus();
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected excursionSeverity(status: ExcursionStatus): TagSeverity {
    return EXCURSION_SEVERITY[status];
  }

  protected formatRange(row: { minAllowedCelsius: number | null; maxAllowedCelsius: number | null }): string {
    if (row.minAllowedCelsius === null && row.maxAllowedCelsius === null) {
      return '—';
    }

    return `${row.minAllowedCelsius ?? '−∞'} … ${row.maxAllowedCelsius ?? '∞'} °C`;
  }

  protected formatDuration(minutes: number | null): string {
    if (minutes === null) {
      return '—';
    }

    if (minutes < 60) {
      return this.translate.instant('coldChain.minutes', { minutes });
    }

    return this.translate.instant('coldChain.hoursAndMinutes', {
      hours: Math.floor(minutes / 60),
      minutes: minutes % 60,
    });
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'status');
    this.activeTab.set(tab);

    if (tab === 'excursions') {
      this.loadExcursions();
    } else if (tab === 'readings') {
      this.loadReadings();
    }
  }

  protected onExcursionStatusChange(value: ExcursionStatus | null): void {
    this.excursionStatusFilter.set(value);
    this.loadExcursions();
  }

  protected onExcursionsOnlyChange(value: boolean): void {
    this.excursionsOnly.set(value);
    this.loadReadings();
  }

  protected openRecord(): void {
    this.readingForm.reset({
      warehouseId: this.warehouses()[0]?.id ?? '',
      locationId: '',
      temperatureCelsius: null,
      source: 'Manual',
      notes: '',
    });
    this.recordOpen.set(true);
  }

  protected closeRecord(): void {
    this.recordOpen.set(false);
  }

  protected onRecordVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeRecord();
    }
  }

  protected submitReading(): void {
    if (this.readingForm.invalid) {
      return;
    }

    const value = this.readingForm.getRawValue();

    this.coldChainService
      .recordReading(
        {
          warehouseId: value.warehouseId,
          temperatureCelsius: value.temperatureCelsius ?? 0,
          locationId: value.locationId || null,
          readingAt: null,
          source: value.source,
          humidityPercent: null,
          deviceReference: null,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('coldChain.readingRecordedToast'));
          this.closeRecord();
          this.loadStatus();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('coldChain.saveError'));
        },
      });
  }

  protected openReview(row: TemperatureExcursion): void {
    this.reviewForm.reset({ stockIsUsable: false, reviewNotes: '' });
    this.reviewFor.set(row);
  }

  protected closeReview(): void {
    this.reviewFor.set(null);
  }

  protected onReviewVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeReview();
    }
  }

  protected submitReview(): void {
    const excursion = this.reviewFor();
    if (!excursion || this.reviewForm.invalid) {
      return;
    }

    const value = this.reviewForm.getRawValue();

    this.coldChainService
      .reviewExcursion(
        excursion.id,
        { stockIsUsable: value.stockIsUsable, reviewNotes: value.reviewNotes },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('coldChain.reviewedToast'));
          this.closeReview();
          this.loadExcursions();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('coldChain.saveError'));
        },
      });
  }

  private loadStatus(): void {
    this.loading.set(true);

    this.coldChainService.getStatus(null).subscribe({
      next: (rows) => {
        this.status.set([...rows]);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('coldChain.loadError'));
        this.loading.set(false);
      },
    });
  }

  private loadExcursions(): void {
    this.coldChainService.listExcursions(null, this.excursionStatusFilter()).subscribe({
      next: (rows) => this.excursions.set([...rows]),
      error: () => this.toastService.error(this.translate.instant('coldChain.loadError')),
    });
  }

  private loadReadings(): void {
    this.coldChainService.listReadings(null, null, this.excursionsOnly()).subscribe({
      next: (rows) => this.readings.set([...rows]),
      error: () => this.toastService.error(this.translate.instant('coldChain.loadError')),
    });
  }
}
