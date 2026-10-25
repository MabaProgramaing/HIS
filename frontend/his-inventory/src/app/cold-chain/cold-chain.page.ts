import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, PermissionService, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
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
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    InputTextModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  // DatePipe and DecimalPipe are also used from the columns' cell callbacks (not only the template).
  providers: [DatePipe, DecimalPipe],
  template: `
    <his-inventory-page [title]="'nav.coldChain' | translate"
      [subtitle]="'coldChain.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:coldchain:record')) {
            <p-button
          actions [label]="'coldChain.recordReading' | translate" (onClick)="openRecord()" />
          }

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

              <gl-data-table
                [items]="status()"
                [columns]="statusColumns()"
                [loading]="loading()"
                [lazy]="false"
                [rowKey]="'locationId'"
                [rowClass]="statusRowClass"
              >
                <ng-template glCell="location" let-row>
                  <strong>{{ row.locationCode }}</strong>
                  <span class="cold-chain__location-name">{{ row.locationName }}</span>
                </ng-template>
                <ng-template glCell="status" let-row>
                  @if (row.hasNeverBeenRead) {
                    <p-tag severity="warn" [value]="'coldChain.neverReadTag' | translate" />
                  } @else if (row.isCurrentlyOutOfRange) {
                    <p-tag severity="danger" [value]="'coldChain.outOfRange' | translate" />
                  } @else {
                    <p-tag severity="success" [value]="'coldChain.inRange' | translate" />
                  }
                </ng-template>
              </gl-data-table>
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

              <gl-data-table
                [items]="excursions()"
                [columns]="excursionColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [rowClass]="excursionRowClass"
              >
                <ng-template glCell="duration" let-row>
                  @if (row.isOngoing) {
                    <span class="cold-chain__ongoing">{{ 'coldChain.ongoing' | translate }}</span>
                  } @else {
                    {{ formatDuration(row.durationMinutes) }}
                  }
                </ng-template>
                <ng-template glCell="status" let-row>
                  <p-tag
                    [severity]="excursionSeverity(row.status)"
                    [value]="'coldChain.excursionStatusValue.' + row.status | translate"
                  />
                </ng-template>
                <ng-template glCell="actions" let-row>
                  @if (
                    !row.isOngoing &&
                    (row.status === 'Open' || row.status === 'UnderReview') &&
                    permissionService.hasPermission('inventory:coldchain:review')
                  ) {
                    <p-button [text]="true" [label]="'coldChain.review' | translate" (onClick)="openReview(row)" />
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>

            <p-tabpanel value="readings">
              <div class="cold-chain__filters">
                <label class="inventory-checkbox" for="excursions-only">
                  <p-checkbox
                    inputId="excursions-only"
                    [ngModel]="excursionsOnly()"
                    (ngModelChange)="onExcursionsOnlyChange($event)"
                    [binary]="true"
                  />
                  {{ 'coldChain.excursionsOnly' | translate }}
                </label>
              </div>

              <gl-data-table
                [items]="readings()"
                [columns]="readingColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [rowClass]="readingRowClass"
              >
                <ng-template glCell="temperature" let-row>
                  {{ row.temperatureCelsius | number: '1.1-1' }} °C
                  @if (row.isExcursion) {
                    <p-tag
                      severity="danger"
                      [value]="'coldChain.byDegrees' | translate: { degrees: row.deviationCelsius }"
                    />
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="recordOpen()"
        (visibleChange)="onRecordVisibleChange($event)"
        [header]="'coldChain.recordReading' | translate"
        [submitDisabled]="readingForm.invalid"
        (submitted)="submitReading()"
        (cancelled)="closeRecord()"
      >
        <div [formGroup]="readingForm" class="cold-chain__form">
          <label class="inventory-field" for="cc-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="cc-warehouse"
              formControlName="warehouseId"
              [placeholder]="'common.warehousePlaceholder' | translate"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="cc-location">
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

          <label class="inventory-field" for="cc-temp">
            {{ 'coldChain.temperature' | translate }}
            <input id="cc-temp" pInputText type="number" step="0.1" formControlName="temperatureCelsius" />
          </label>

          <label class="inventory-field" for="cc-source">
            {{ 'coldChain.source' | translate }}
            <p-select
              inputId="cc-source"
              formControlName="source"
              [options]="sourceOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="cc-notes">
            {{ 'replenishment.notes' | translate }}
            <input id="cc-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'coldChain.recordHint' | translate }}
          </p-message>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="reviewFor() !== null"
        (visibleChange)="onReviewVisibleChange($event)"
        [header]="'coldChain.reviewDialogTitle' | translate"
        [submitDisabled]="reviewForm.invalid"
        [submitLabel]="'coldChain.recordAssessment' | translate"
        (submitted)="submitReview()"
        (cancelled)="closeReview()"
      >
        @if (reviewFor(); as excursion) {
          <div [formGroup]="reviewForm" class="cold-chain__form">
            <p-message severity="warn" [closable]="false">
              {{
                'coldChain.reviewHint'
                  | translate: { peak: excursion.peakTemperatureCelsius, duration: formatDuration(excursion.durationMinutes) }
              }}
            </p-message>

            <label class="inventory-checkbox" for="cc-usable">
              <p-checkbox inputId="cc-usable" formControlName="stockIsUsable" [binary]="true" />
              {{ 'coldChain.stockIsUsable' | translate }}
            </label>

            <label class="inventory-field" for="cc-review-notes">
              {{ 'coldChain.reviewNotes' | translate }}
              <textarea id="cc-review-notes" pTextarea rows="4" formControlName="reviewNotes"></textarea>
            </label>
          </div>
        }
      </his-inventory-form-dialog>
      `,
  styleUrl: './cold-chain.page.scss',
})
export class ColdChainPage {
  private readonly coldChainService = inject(ColdChainService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly datePipe = inject(DatePipe);
  private readonly decimalPipe = inject(DecimalPipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly statusColumns = computed<DataTableColumn<ColdChainStatus>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'location', header: this.translate.instant('coldChain.location'), alwaysVisible: true },
      { key: 'warehouseName', header: this.translate.instant('common.warehouse') },
      { key: 'allowedRange', header: this.translate.instant('coldChain.allowedRange'), cell: (row) => this.formatRange(row) },
      {
        key: 'latest',
        header: this.translate.instant('coldChain.latest'),
        cell: (row) =>
          row.latestTemperatureCelsius !== null ? `${this.decimalPipe.transform(row.latestTemperatureCelsius, '1.1-1')} °C` : '—',
      },
      {
        key: 'lastRead',
        header: this.translate.instant('coldChain.lastRead'),
        cell: (row) => (row.latestReadingAt ? this.datePipe.transform(row.latestReadingAt, 'short') ?? '' : '—'),
      },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  /** A fridge out of range or never read needs attention the moment the tab opens. */
  protected readonly statusRowClass = (row: ColdChainStatus): string =>
    row.isCurrentlyOutOfRange || row.hasNeverBeenRead ? 'cold-chain__row--alert' : '';

  protected readonly excursionColumns = computed<DataTableColumn<TemperatureExcursion>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      {
        key: 'location',
        header: this.translate.instant('coldChain.location'),
        cell: (row) => row.locationCode ?? row.warehouseName,
      },
      {
        key: 'peak',
        header: this.translate.instant('coldChain.peak'),
        cell: (row) => `${this.decimalPipe.transform(row.peakTemperatureCelsius, '1.1-1')} °C`,
      },
      { key: 'duration', header: this.translate.instant('coldChain.duration') },
      { key: 'readingCount', header: this.translate.instant('coldChain.readingCount') },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'actions', header: '', exportable: false },
    ];
  });

  /** An ongoing excursion is the one still unfolding, so it stays visually flagged until it ends. */
  protected readonly excursionRowClass = (row: TemperatureExcursion): string => (row.isOngoing ? 'cold-chain__row--alert' : '');

  protected readonly readingColumns = computed<DataTableColumn<TemperatureReading>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'readAt',
        header: this.translate.instant('coldChain.readAt'),
        alwaysVisible: true,
        cell: (row) => this.datePipe.transform(row.readingAt, 'short') ?? '',
      },
      {
        key: 'location',
        header: this.translate.instant('coldChain.location'),
        cell: (row) => row.locationCode ?? row.warehouseName,
      },
      { key: 'temperature', header: this.translate.instant('coldChain.temperature') },
      { key: 'allowedRange', header: this.translate.instant('coldChain.allowedRange'), cell: (row) => this.formatRange(row) },
      {
        key: 'source',
        header: this.translate.instant('coldChain.source'),
        cell: (row) => this.translate.instant('coldChain.sourceValue.' + row.source),
      },
      { key: 'device', header: this.translate.instant('coldChain.device'), cell: (row) => row.deviceReference ?? '—' },
    ];
  });

  /** A reading that landed outside the allowed range is the one worth a second look in the list. */
  protected readonly readingRowClass = (row: TemperatureReading): string => (row.isExcursion ? 'cold-chain__row--alert' : '');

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
