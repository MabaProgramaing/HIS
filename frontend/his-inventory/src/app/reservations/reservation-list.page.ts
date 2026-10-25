import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  LocalizedNamePipe,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  RESERVATION_STATUSES,
  RESERVATION_STRENGTHS,
  RESERVATION_TYPES,
  ReservationCoverage,
  ReservationStatus,
  ReservationStrength,
  ReservationType,
  StockReservation,
} from './reservation.models';
import { ReservationService } from './reservation.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<ReservationStatus, TagSeverity> = {
  Active: 'info',
  Consumed: 'success',
  Released: 'secondary',
  Expired: 'warn',
};

@Component({
  selector: 'his-inventory-reservation-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    DecimalPipe,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    DatePickerModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DatePipe/DecimalPipe are also injected directly for the tables' `columns()` cell callbacks.
  providers: [DatePipe, DecimalPipe],
  template: `
    <his-inventory-page [title]="'nav.reservations' | translate"
      [subtitle]="'reservations.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:reservations:write')) {
            <p-button
          actions [label]="'reservations.create' | translate" (onClick)="openCreate()" />
          }

        <p-tabs value="list">
          <p-tablist>
            <p-tab value="list">{{ 'reservations.tabList' | translate }}</p-tab>
            <p-tab value="coverage">{{ 'reservations.tabCoverage' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="list">
              @if (loadError(); as error) {
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ error }}</p>
                  <p-button
                    severity="secondary"
                    [outlined]="true"
                    [label]="'common.retry' | translate"
                    (onClick)="reload()"
                  />
                </div>
              } @else {
                <gl-data-table
                  [items]="reservations()"
                  [columns]="listColumns()"
                  [loading]="loading()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [searchable]="true"
                  [search]="search()"
                  (searchChange)="onSearchChange($event)"
                  [showFiltersButton]="true"
                  [activeFilterSummary]="activeFilterSummary()"
                  [rowActions]="rowActions()"
                  (clearFilters)="onStatusFilterChange(null); onTypeFilterChange(null)"
                >
                  <ng-template glFilters>
                    <p-select
                      [ngModel]="statusFilter()"
                      (ngModelChange)="onStatusFilterChange($event)"
                      [options]="statusOptions()"
                      optionLabel="label"
                      optionValue="value"
                      [showClear]="true"
                      [placeholder]="'reservations.allStatuses' | translate"
                    />

                    <p-select
                      [ngModel]="typeFilter()"
                      (ngModelChange)="onTypeFilterChange($event)"
                      [options]="typeOptions()"
                      optionLabel="label"
                      optionValue="value"
                      [showClear]="true"
                      [placeholder]="'reservations.allTypes' | translate"
                    />
                  </ng-template>
                  <ng-template glCell="item" let-row>
                    {{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}
                  </ng-template>
                  <ng-template glCell="warehouse" let-row>
                    {{ row.warehouseName | localizedName: row.warehouseArabicName }}
                  </ng-template>
                  <ng-template glCell="status" let-row>
                    <p-tag [severity]="severity(row.status)" [value]="'reservations.statusValue.' + row.status | translate" />
                  </ng-template>
                </gl-data-table>
              }

              @if (hasMore()) {
                <div class="reservation-list__load-more">
                  <p-button
                    severity="secondary"
                    [outlined]="true"
                    [loading]="loading()"
                    [label]="'items.list.loadMore' | translate"
                    (onClick)="loadMore()"
                  />
                </div>
              }
            </p-tabpanel>

            <p-tabpanel value="coverage">
              <gl-data-table
                [items]="coverage()"
                [columns]="coverageColumns()"
                [loading]="coverageLoading()"
                [lazy]="false"
              >
                <ng-template glCell="item" let-row>
                  {{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}
                </ng-template>
                <ng-template glCell="warehouse" let-row>
                  {{ row.warehouseName | localizedName: row.warehouseArabicName }}
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [header]="'reservations.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'reservations.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="reservation-list__form">
          <label class="inventory-field" for="reservation-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="reservation-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="reservation-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="reservation-warehouse"
              formControlName="warehouseId"
              [placeholder]="'common.warehousePlaceholder' | translate"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="reservation-quantity">
            {{ 'common.quantity' | translate }}
            <input id="reservation-quantity" pInputText type="number" min="0" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="reservation-type">
            {{ 'reservations.type' | translate }}
            <p-select
              inputId="reservation-type"
              formControlName="type"
              [placeholder]="'common.choosePlaceholder' | translate"
              [options]="typeOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="reservation-strength">
            {{ 'reservations.strength' | translate }}
            <p-select
              inputId="reservation-strength"
              formControlName="strength"
              [options]="strengthOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'reservations.strengthHint' | translate }}
          </p-message>

          <label class="inventory-field" for="reservation-expiry">
            {{ 'reservations.expiresAt' | translate }}
            <p-datepicker inputId="reservation-expiry" formControlName="expiresAt" [showTime]="true" dateFormat="yy-mm-dd" />
          </label>

          <label class="inventory-field" for="reservation-notes">
            {{ 'common.notes' | translate }}
            <input id="reservation-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="!!issuing()"
        (visibleChange)="onIssueDialogVisibleChange($event)"
        [header]="'reservations.issueDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="issueForm.invalid"
        [submitLabel]="'reservations.issue' | translate"
        (submitted)="submitIssue()"
        (cancelled)="closeIssueDialog()"
      >
        @if (issuing(); as reservation) {
          <div [formGroup]="issueForm" class="reservation-list__form">
            <p class="reservation-list__issue-target">
              {{ reservation.itemCode }} ({{ 'reservations.remaining' | translate }}:
              {{ reservation.remainingQuantity | number: '1.0-4' }})
            </p>

            <label class="inventory-field" for="issue-quantity">
              {{ 'common.quantity' | translate }}
              <input
                id="issue-quantity"
                pInputText
                type="number"
                min="0"
                [max]="reservation.remainingQuantity"
                formControlName="quantity"
                [placeholder]="'common.quantityPlaceholder' | translate"
              />
            </label>
          </div>
        }
      </his-inventory-form-dialog>
      `,
  styleUrl: './reservation-list.page.scss',
})
export class ReservationListPage {
  private readonly reservationService = inject(ReservationService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly datePipe = inject(DatePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly reservations = signal<StockReservation[]>([]);
  protected readonly coverage = signal<ReservationCoverage[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly search = signal('');
  protected readonly statusFilter = signal<ReservationStatus | null>(null);
  protected readonly typeFilter = signal<ReservationType | null>(null);
  protected readonly loading = signal(false);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  protected reload(): void {
    this.load(true);
  }

  protected readonly coverageLoading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly submitting = signal(false);
  protected readonly releasingId = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly issuing = signal<StockReservation | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    type: ['Procedure' as ReservationType, [Validators.required]],
    strength: ['Hard' as ReservationStrength, [Validators.required]],
    expiresAt: this.formBuilder.control<Date | null>(null),
    notes: [''],
  });

  protected readonly issueForm = this.formBuilder.nonNullable.group({
    quantity: [0 as number | null, [Validators.required, Validators.min(0.0001)]],
  });

  protected readonly statusOptions = computed(() =>
    RESERVATION_STATUSES.map((value) => ({ value, label: this.translate.instant(`reservations.statusValue.${value}`) })),
  );

  protected readonly typeOptions = computed(() =>
    RESERVATION_TYPES.map((value) => ({ value, label: this.translate.instant(`reservations.reservationType.${value}`) })),
  );

  protected readonly strengthOptions = computed(() =>
    RESERVATION_STRENGTHS.map((value) => ({ value, label: this.translate.instant(`reservations.strengthValue.${value}`) })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const status = this.statusFilter();
    const type = this.typeFilter();
    if (status) summary.push(this.translate.instant(`reservations.statusValue.${status}`));
    if (type) summary.push(this.translate.instant(`reservations.reservationType.${type}`));
    return summary;
  });

  protected readonly listColumns = computed<DataTableColumn<StockReservation>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'item', header: this.translate.instant('common.item') },
      { key: 'warehouse', header: this.translate.instant('common.warehouse') },
      { key: 'type', header: this.translate.instant('reservations.type'), cell: (row) => this.translate.instant('reservations.reservationType.' + row.type) },
      { key: 'strength', header: this.translate.instant('reservations.strength'), cell: (row) => this.translate.instant('reservations.strengthValue.' + row.strength) },
      {
        key: 'remaining',
        header: this.translate.instant('reservations.remaining'),
        cell: (row) => `${this.decimalPipe.transform(row.remainingQuantity, '1.0-4')} / ${this.decimalPipe.transform(row.quantity, '1.0-4')}`,
      },
      {
        key: 'expiresAt',
        header: this.translate.instant('reservations.expiresAt'),
        cell: (row) => (row.expiresAt ? (this.datePipe.transform(row.expiresAt, 'short') ?? '') : '—'),
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly coverageColumns = computed<DataTableColumn<ReservationCoverage>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'warehouse', header: this.translate.instant('common.warehouse') },
      { key: 'available', header: this.translate.instant('reservations.available'), cell: (row) => this.decimalPipe.transform(row.availableQuantity, '1.0-4') ?? '' },
      { key: 'hardReserved', header: this.translate.instant('reservations.hardReserved'), cell: (row) => this.decimalPipe.transform(row.hardReservedQuantity, '1.0-4') ?? '' },
      { key: 'softReserved', header: this.translate.instant('reservations.softReserved'), cell: (row) => this.decimalPipe.transform(row.softReservedQuantity, '1.0-4') ?? '' },
      { key: 'availableToPromise', header: this.translate.instant('reservations.availableToPromise'), cell: (row) => this.decimalPipe.transform(row.availableToPromise, '1.0-4') ?? '' },
      { key: 'activeCount', header: this.translate.instant('reservations.activeCount'), cell: (row) => String(row.activeReservationCount) },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<StockReservation>[]>(() => {
    this.translate.currentLang();
    const canWrite = (row: StockReservation) => row.status === 'Active' && this.permissionService.hasPermission('inventory:reservations:write');
    return [
      {
        icon: 'pi pi-send',
        label: this.translate.instant('reservations.issue'),
        visible: canWrite,
        onClick: (row) => this.openIssue(row),
      },
      {
        icon: 'pi pi-times-circle',
        label: this.translate.instant('reservations.release'),
        severity: 'danger',
        visible: canWrite,
        disabled: (row) => this.releasingId() === row.id,
        onClick: (row) => this.release(row),
      },
    ];
  });

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load(true);
    this.loadCoverage();
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected severity(status: ReservationStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected onStatusFilterChange(status: ReservationStatus | null): void {
    this.statusFilter.set(status);
    this.load(true);
  }

  protected onTypeFilterChange(type: ReservationType | null): void {
    this.typeFilter.set(type);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openCreate(): void {
    this.createForm.reset({
      itemId: '',
      warehouseId: '',
      quantity: 1,
      type: 'Procedure',
      strength: 'Hard',
      expiresAt: null,
      notes: '',
    });
    this.creating.set(true);
  }

  protected closeCreateDialog(): void {
    this.creating.set(false);
  }

  protected onCreateDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeCreateDialog();
    }
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);

    this.reservationService
      .create(
        {
          itemId: value.itemId,
          warehouseId: value.warehouseId,
          quantity: value.quantity ?? 0,
          type: value.type,
          strength: value.strength,
          sourceReferenceId: null,
          sourceReferenceType: null,
          stockLotId: null,
          locationId: null,
          expiresAt: value.expiresAt ? value.expiresAt.toISOString() : null,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('reservations.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.refresh();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('reservations.createError'));
          this.submitting.set(false);
        },
      });
  }

  protected openIssue(reservation: StockReservation): void {
    this.issueForm.reset({ quantity: reservation.remainingQuantity });
    this.issuing.set(reservation);
  }

  protected closeIssueDialog(): void {
    this.issuing.set(null);
  }

  protected onIssueDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeIssueDialog();
    }
  }

  protected submitIssue(): void {
    // The frame's submit sits outside the @if that names the reservation, so it is read from the signal.
    const reservation = this.issuing();

    if (!reservation || this.issueForm.invalid) {
      return;
    }

    const value = this.issueForm.getRawValue();
    this.submitting.set(true);

    this.reservationService
      .issue(
        reservation.id,
        { quantity: value.quantity ?? 0, destinationWarehouseId: null, referenceNumber: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('reservations.issuedToast'));
          this.submitting.set(false);
          this.closeIssueDialog();
          this.refresh();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('reservations.issueError'));
          this.submitting.set(false);
        },
      });
  }

  protected async release(reservation: StockReservation): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('reservations.releaseConfirmTitle'),
      message: this.translate.instant('reservations.releaseConfirmMessage'),
      confirmLabel: this.translate.instant('reservations.release'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.releasingId.set(reservation.id);

    this.reservationService.release(reservation.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('reservations.releasedToast'));
        this.releasingId.set(null);
        this.refresh();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('reservations.releaseError'));
        this.releasingId.set(null);
      },
    });
  }

  /** Any change to a reservation moves stock, so the coverage figures move with it. */
  private refresh(): void {
    this.load(true);
    this.loadCoverage();
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.reservations.set([]);
    }

    this.loading.set(true);

    this.reservationService
      .list(this.search() || null, this.nextCursor, { status: this.statusFilter(), type: this.typeFilter() })
      .subscribe({
        next: (page) => {
          this.reservations.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('reservations.loadError'));
          this.loading.set(false);
        },
      });
  }

  private loadCoverage(): void {
    this.coverageLoading.set(true);

    this.reservationService.coverage().subscribe({
      next: (rows) => {
        this.coverage.set(rows);
        this.coverageLoading.set(false);
      },
      error: () => {
        this.coverageLoading.set(false);
      },
    });
  }
}
