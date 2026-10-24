import { Router } from '@angular/router';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { createStatusTotals } from '../shared/status-totals';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  DISPOSAL_METHODS,
  DISPOSAL_REASONS,
  DISPOSAL_SOURCE_STATUSES,
  DISPOSAL_STATUSES,
  DisposalMethod,
  DisposalReason,
  DisposalRequest,
  DisposalRequestStatus,
  DisposalSourceStockStatus,
} from './disposal.models';
import { DisposalService } from './disposal.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<DisposalRequestStatus, TagSeverity> = {
  Draft: 'secondary',
  Submitted: 'info',
  PendingExternalApproval: 'info',
  Approved: 'warn',
  Disposed: 'danger',
  Rejected: 'secondary',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-disposal-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ClickableRowDirective,
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    InventoryListPageComponent,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.disposals' | translate"
      [subtitle]="'disposals.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:disposals:write')) {
            <p-button
          actions [label]="'disposals.create' | translate" (onClick)="openCreate()" />
          }

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-hourglass" aria-hidden="true"></i></span>
              {{ 'disposals.kpiAwaiting' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().awaitingApproval ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-verified" aria-hidden="true"></i></span>
              {{ 'disposals.kpiApproved' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().approved ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-trash" aria-hidden="true"></i></span>
              {{ 'disposals.kpiDisposed' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().disposed ?? '—' }}</span>
          </div>
        </div>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="disposals().length"
        [totalCount]="totalCount()"
        [hasMore]="hasMore()"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (loadMore)="loadMore()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
            <p-iconfield class="disposal-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'disposals.searchPlaceholder' | translate"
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
              [placeholder]="'disposals.allStatuses' | translate"
            />

            <p-select
              [ngModel]="reasonFilter()"
              (ngModelChange)="onReasonFilterChange($event)"
              [options]="reasonOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'disposals.allReasons' | translate"
            />
        </ng-container>

          <p-table [value]="disposals()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.quantity' | translate }}</th>
                <th>{{ 'disposals.reason' | translate }}</th>
                <th>{{ 'disposals.method' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="openDetail(row)" hisInventoryClickableRow (rowActivate)="openDetail(row)" class="disposal-list__row">
                <td>{{ row.number }}</td>
                <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                <td>{{ row.quantity | number: '1.0-4' }}</td>
                <td>{{ 'disposals.reasonValue.' + row.reason | translate }}</td>
                <td>{{ 'disposals.methodValue.' + row.method | translate }}</td>
                <td>
                  <p-tag
                    [severity]="statusSeverity(row.status)"
                    [value]="'disposals.statusValue.' + row.status | translate"
                  />
                </td>
                <td class="disposal-list__row-actions" (click)="$event.stopPropagation()">
                  @if (row.status === 'Draft' && permissionService.hasPermission('inventory:disposals:write')) {
                    <p-button [text]="true" [label]="'disposals.submit' | translate" (onClick)="submit(row)" />
                  }

                  @if (
                    (row.status === 'Submitted' || row.status === 'PendingExternalApproval') &&
                    permissionService.hasPermission('inventory:disposals:approve')
                  ) {
                    <p-button [text]="true" [label]="'disposals.approve' | translate" (onClick)="approve(row)" />
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'disposals.reject' | translate"
                      (onClick)="reject(row)"
                    />
                  }

                  @if (row.status === 'Approved' && permissionService.hasPermission('inventory:disposals:dispose')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [label]="'disposals.recordDestruction' | translate"
                      (onClick)="openDispose(row)"
                    />
                  }

                  @if (
                    row.status !== 'Disposed' &&
                    row.status !== 'Cancelled' &&
                    permissionService.hasPermission('inventory:disposals:write')
                  ) {
                    <p-button
                      severity="secondary"
                      [text]="true"
                      [label]="'common.cancel' | translate"
                      (onClick)="cancel(row)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-trash" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'disposals.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'disposals.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
      </his-inventory-list-page>

      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [header]="'disposals.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'disposals.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="disposal-list__form">
          <label class="inventory-field" for="disposal-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="disposal-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="disposal-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="disposal-warehouse"
              formControlName="warehouseId"
              [placeholder]="'common.warehousePlaceholder' | translate"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="disposal-source-status">
            {{ 'disposals.sourceStatus' | translate }}
            <p-select
              inputId="disposal-source-status"
              formControlName="sourceStockStatus"
              [options]="sourceStatusOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="disposal-quantity">
            {{ 'common.quantity' | translate }}
            <input id="disposal-quantity" pInputText type="number" min="0" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="disposal-reason">
            {{ 'disposals.reason' | translate }}
            <p-select
              inputId="disposal-reason"
              formControlName="reason"
              [placeholder]="'common.choosePlaceholder' | translate"
              [options]="reasonOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="disposal-method">
            {{ 'disposals.method' | translate }}
            <p-select
              inputId="disposal-method"
              formControlName="method"
              [options]="methodOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="disposal-value">
            {{ 'disposals.estimatedValue' | translate }}
            <input id="disposal-value" pInputText type="number" min="0" formControlName="estimatedValue" />
          </label>

          <label class="inventory-field" for="disposal-justification">
            {{ 'disposals.justification' | translate }}
            <input id="disposal-justification" pInputText formControlName="justification" />
          </label>

          <label class="inventory-checkbox" for="disposal-submit-now">
            <p-checkbox inputId="disposal-submit-now" formControlName="submitImmediately" [binary]="true" />
            {{ 'disposals.submitImmediately' | translate }}
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'disposals.createHint' | translate }}
          </p-message>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="disposing() !== null"
        (visibleChange)="onDisposeDialogVisibleChange($event)"
        [header]="'disposals.recordDestruction' | translate"
        [saving]="submitting()"
        [submitLabel]="'disposals.confirmDestruction' | translate"
        (submitted)="submitDispose()"
        (cancelled)="closeDisposeDialog()"
      >
        <div [formGroup]="disposeForm" class="disposal-list__form">
          <p-message severity="warn" [closable]="false">
            {{ 'disposals.disposeWarning' | translate }}
          </p-message>

          <label class="inventory-field" for="dispose-certificate">
            {{ 'disposals.certificateReference' | translate }}
            <input id="dispose-certificate" pInputText formControlName="destructionCertificateReference" />
          </label>

          <label class="inventory-field" for="dispose-witness">
            {{ 'disposals.witness' | translate }}
            <input id="dispose-witness" pInputText formControlName="witnessedByUserId" />
          </label>
        </div>
      </his-inventory-form-dialog>
      `,
  styleUrl: './disposal-list.page.scss',
})
export class DisposalListPage {
  private readonly disposalService = inject(DisposalService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly disposals = signal<DisposalRequest[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly search = signal('');
  protected readonly statusFilter = signal<DisposalRequestStatus | null>(null);
  protected readonly reasonFilter = signal<DisposalReason | null>(null);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  /** How many rows match the filters in total, now that the API reports it. */
  protected readonly totalCount = signal<number | undefined>(undefined);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an
   * empty table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const status = this.statusFilter();
    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('disposals.statusValue.' + status)}`);
    }

    const reason = this.reasonFilter();
    if (reason) {
      chips.push(`${this.translate.instant('disposals.reason')}: ${this.translate.instant('disposals.reasonValue.' + reason)}`);
    }

    return chips;
  });

  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);
  protected readonly disposing = signal<DisposalRequest | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    itemId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    sourceStockStatus: ['Quarantine' as DisposalSourceStockStatus, [Validators.required]],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    reason: ['Expired' as DisposalReason, [Validators.required]],
    method: ['PharmaceuticalWaste' as DisposalMethod, [Validators.required]],
    estimatedValue: [null as number | null],
    justification: ['', [Validators.required, Validators.maxLength(1024)]],
    submitImmediately: [true],
  });

  protected readonly disposeForm = this.formBuilder.nonNullable.group({
    destructionCertificateReference: [''],
    witnessedByUserId: [''],
  });

  protected readonly reasonOptions = computed(() =>
    DISPOSAL_REASONS.map((value) => ({ value, label: this.translate.instant(`disposals.reasonValue.${value}`) })),
  );

  protected readonly methodOptions = computed(() =>
    DISPOSAL_METHODS.map((value) => ({ value, label: this.translate.instant(`disposals.methodValue.${value}`) })),
  );

  protected readonly statusOptions = computed(() =>
    DISPOSAL_STATUSES.map((value) => ({ value, label: this.translate.instant(`disposals.statusValue.${value}`) })),
  );

  protected readonly sourceStatusOptions = computed(() =>
    DISPOSAL_SOURCE_STATUSES.map((value) => ({
      value,
      label: this.translate.instant(`disposals.sourceStatusValue.${value}`),
    })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  /** Approval is the gate that matters here, so the tiles track where requests are stuck. */
  /**
   * Real totals per status, asked of the API rather than tallied from the rows on screen.
   */
  private readonly statusTotals = createStatusTotals<DisposalRequestStatus>(
    ['Submitted', 'PendingExternalApproval', 'Approved', 'Disposed'],
    (status) => this.disposalService.list(null, null, { status }),
  );

  /**
   * "Awaiting approval" spans two statuses, so it is the sum of two counts -- and stays unknown
   * until both have arrived, rather than briefly showing half the true figure.
   */
  protected readonly kpis = computed(() => {
    const counts = this.statusTotals.counts();
    const internal = counts.Submitted;
    const external = counts.PendingExternalApproval;

    return {
      awaitingApproval:
        internal !== undefined && external !== undefined ? internal + external : undefined,
      approved: counts.Approved,
      disposed: counts.Disposed,
    };
  });

  private nextCursor: string | null = null;
  private searchDebounce: number | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/disposals',
    name: 'disposals',
    params: { search: this.search() || undefined, status: this.statusFilter() ?? undefined, reason: this.reasonFilter() ?? undefined },
  }));

  constructor() {
    this.load(true);
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }


  /** Rows open the full record; the action buttons stop propagation so they still act in place. */
  protected openDetail(row: { id: string }): void {
    this.router.navigate(['/disposals', row.id]);
  }

  protected statusSeverity(status: DisposalRequestStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = window.setTimeout(() => this.load(true), 300);
  }

  protected onStatusFilterChange(value: DisposalRequestStatus | null): void {
    this.statusFilter.set(value);
    this.load(true);
  }

  protected onReasonFilterChange(value: DisposalReason | null): void {
    this.reasonFilter.set(value);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openCreate(): void {
    this.createForm.reset({
      itemId: '',
      warehouseId: '',
      sourceStockStatus: 'Quarantine',
      quantity: 1,
      reason: 'Expired',
      method: 'PharmaceuticalWaste',
      estimatedValue: null,
      justification: '',
      submitImmediately: true,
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

  protected openDispose(row: DisposalRequest): void {
    this.disposeForm.reset({ destructionCertificateReference: '', witnessedByUserId: '' });
    this.disposing.set(row);
  }

  protected closeDisposeDialog(): void {
    this.disposing.set(null);
  }

  protected onDisposeDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeDisposeDialog();
    }
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);

    this.disposalService
      .create(
        {
          itemId: value.itemId,
          quantity: value.quantity ?? 0,
          warehouseId: value.warehouseId,
          reason: value.reason,
          method: value.method,
          justification: value.justification,
          sourceStockStatus: value.sourceStockStatus,
          locationId: null,
          stockLotId: null,
          stockSerialId: null,
          estimatedValue: value.estimatedValue,
          notes: null,
          submitImmediately: value.submitImmediately,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('disposals.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('disposals.createError'));
          this.submitting.set(false);
        },
      });
  }

  protected submitDispose(): void {
    const row = this.disposing();
    if (!row) {
      return;
    }

    const value = this.disposeForm.getRawValue();
    this.submitting.set(true);

    this.disposalService
      .dispose(
        row.id,
        {
          witnessedByUserId: value.witnessedByUserId || null,
          destructionCertificateReference: value.destructionCertificateReference || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('disposals.disposedToast'));
          this.submitting.set(false);
          this.closeDisposeDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('disposals.disposeError'));
          this.submitting.set(false);
        },
      });
  }

  protected submit(row: DisposalRequest): void {
    this.act(this.disposalService.submit(row.id, crypto.randomUUID()), 'disposals.submittedToast', 'disposals.submitError');
  }

  protected async approve(row: DisposalRequest): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('disposals.approveConfirmTitle'),
      message: this.translate.instant('disposals.approveConfirmMessage'),
      confirmLabel: this.translate.instant('disposals.approve'),
    });

    if (!confirmed) {
      return;
    }

    this.act(
      this.disposalService.approve(row.id, crypto.randomUUID()),
      'disposals.approvedToast',
      'disposals.approveError',
    );
  }

  protected reject(row: DisposalRequest): void {
    this.act(
      this.disposalService.reject(row.id, null, crypto.randomUUID()),
      'disposals.rejectedToast',
      'disposals.rejectError',
    );
  }

  protected cancel(row: DisposalRequest): void {
    this.act(this.disposalService.cancel(row.id, crypto.randomUUID()), 'disposals.cancelledToast', 'disposals.cancelError');
  }

  private act(action: ReturnType<DisposalService['submit']>, successKey: string, errorKey: string): void {
    action.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant(errorKey));
      },
    });
  }

  protected clearFilters(): void {
    this.search.set('');
    this.statusFilter.set(null);
    this.reasonFilter.set(null);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);
    if (reset) {
      this.nextCursor = null;
      this.disposals.set([]);
      this.statusTotals.refresh();
    }

    this.loading.set(true);

    this.disposalService
      .list(this.search() || null, this.nextCursor, { status: this.statusFilter(), reason: this.reasonFilter() })
      .subscribe({
        next: (page) => {
          this.disposals.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('disposals.loadError'));
          this.loading.set(false);
        },
      });
  }
}
