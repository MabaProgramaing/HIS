import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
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
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DatePickerModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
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
              <div class="reservation-list__filters">
                <p-iconfield class="reservation-list__search">
                  <p-inputicon styleClass="pi pi-search" />
                  <input
                    pInputText
                    [placeholder]="'reservations.searchPlaceholder' | translate"
                    [ngModel]="search()"
                    (ngModelChange)="onSearchChange($event)"
                  />
                </p-iconfield>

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
              </div>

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
                  <div class="reservation-list__card">
                  <p-table [value]="reservations()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                        <th>{{ 'common.item' | translate }}</th>
                        <th>{{ 'common.warehouse' | translate }}</th>
                        <th>{{ 'reservations.type' | translate }}</th>
                        <th>{{ 'reservations.strength' | translate }}</th>
                        <th>{{ 'reservations.remaining' | translate }}</th>
                        <th>{{ 'reservations.expiresAt' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th></th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-row>
                      <tr>
                        <td>{{ row.number }}</td>
                        <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                        <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                        <td>{{ 'reservations.reservationType.' + row.type | translate }}</td>
                        <td>{{ 'reservations.strengthValue.' + row.strength | translate }}</td>
                        <td>{{ row.remainingQuantity | number: '1.0-4' }} / {{ row.quantity | number: '1.0-4' }}</td>
                        <td>{{ row.expiresAt ? (row.expiresAt | date: 'short') : '—' }}</td>
                        <td>
                          <p-tag
                            [severity]="severity(row.status)"
                            [value]="'reservations.statusValue.' + row.status | translate"
                          />
                        </td>
                        <td class="reservation-list__row-actions">
                          @if (row.status === 'Active' && permissionService.hasPermission('inventory:reservations:write')) {
                            <p-button [text]="true" [label]="'reservations.issue' | translate" (onClick)="openIssue(row)" />
                            <p-button
                              severity="danger"
                              [text]="true"
                              [loading]="releasingId() === row.id"
                              [label]="'reservations.release' | translate"
                              (onClick)="release(row)"
                            />
                          }
                        </td>
                      </tr>
                    </ng-template>
                    <ng-template #emptymessage>
                      <tr>
                        <td colspan="9">
                          <div class="inventory-empty">
                            <span class="inventory-empty__icon"><i class="pi pi-bookmark" aria-hidden="true"></i></span>
                            <p class="inventory-empty__title">{{ 'reservations.emptyTitle' | translate }}</p>
                            <p class="inventory-empty__subtitle">{{ 'reservations.emptySubtitle' | translate }}</p>
                          </div>
                        </td>
                      </tr>
                    </ng-template>
                  </p-table>
                </div>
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
              <div class="reservation-list__card">
                <p-table [value]="coverage()" [loading]="coverageLoading()" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th>{{ 'common.warehouse' | translate }}</th>
                      <th>{{ 'reservations.available' | translate }}</th>
                      <th>{{ 'reservations.hardReserved' | translate }}</th>
                      <th>{{ 'reservations.softReserved' | translate }}</th>
                      <th>{{ 'reservations.availableToPromise' | translate }}</th>
                      <th>{{ 'reservations.activeCount' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                      <td>{{ row.warehouseName | localizedName: row.warehouseArabicName }}</td>
                      <td>{{ row.availableQuantity | number: '1.0-4' }}</td>
                      <td>{{ row.hardReservedQuantity | number: '1.0-4' }}</td>
                      <td>{{ row.softReservedQuantity | number: '1.0-4' }}</td>
                      <td>{{ row.availableToPromise | number: '1.0-4' }}</td>
                      <td>{{ row.activeReservationCount }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="7">
                        <div class="inventory-empty">
                          <p class="inventory-empty__title">{{ 'reservations.coverageEmptyTitle' | translate }}</p>
                          <p class="inventory-empty__subtitle">{{ 'reservations.coverageEmptySubtitle' | translate }}</p>
                        </div>
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>

      <p-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'reservations.createDialogTitle' | translate"
      >
        <form [formGroup]="createForm" (ngSubmit)="submitCreate()" class="reservation-list__form">
          <label class="inventory-field" for="reservation-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="reservation-item"
              formControlName="itemId"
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
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="reservation-quantity">
            {{ 'common.quantity' | translate }}
            <input id="reservation-quantity" pInputText type="number" min="0" formControlName="quantity" />
          </label>

          <label class="inventory-field" for="reservation-type">
            {{ 'reservations.type' | translate }}
            <p-select
              inputId="reservation-type"
              formControlName="type"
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
            <input id="reservation-notes" pInputText formControlName="notes" />
          </label>

          <div class="inventory-dialog-actions">
            <p-button
              type="button"
              severity="secondary"
              [text]="true"
              [label]="'common.cancel' | translate"
              (onClick)="closeCreateDialog()"
            />
            <p-button
              type="submit"
              [loading]="submitting()"
              [disabled]="createForm.invalid"
              [label]="'reservations.create' | translate"
            />
          </div>
        </form>
      </p-dialog>

      <p-dialog
        [visible]="!!issuing()"
        (visibleChange)="onIssueDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '28rem' }"
        [header]="'reservations.issueDialogTitle' | translate"
      >
        @if (issuing(); as reservation) {
          <form [formGroup]="issueForm" (ngSubmit)="submitIssue(reservation)" class="reservation-list__form">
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
              />
            </label>

            <div class="inventory-dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeIssueDialog()"
              />
              <p-button
                type="submit"
                [loading]="submitting()"
                [disabled]="issueForm.invalid"
                [label]="'reservations.issue' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>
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

  protected submitIssue(reservation: StockReservation): void {
    if (this.issueForm.invalid) {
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
