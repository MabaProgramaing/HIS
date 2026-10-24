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
  RETURN_DISPOSITIONS,
  RETURN_STATUSES,
  RETURN_TYPES,
  RETURNED_CONDITIONS,
  ReturnDisposition,
  ReturnTransaction,
  ReturnTransactionStatus,
  ReturnType,
  ReturnedCondition,
  defaultDispositionFor,
} from './return.models';
import { ReturnService } from './return.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const DISPOSITION_SEVERITY: Record<ReturnDisposition, TagSeverity> = {
  ReturnToAvailable: 'success',
  Quarantine: 'warn',
  Dispose: 'danger',
  RemainBlocked: 'danger',
};

@Component({
  selector: 'his-inventory-return-list-page',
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
    <his-inventory-page [title]="'nav.returns' | translate"
      [subtitle]="'returns.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:returns:write')) {
            <p-button
          actions [label]="'returns.create' | translate" (onClick)="openCreate()" />
          }

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-file-edit" aria-hidden="true"></i></span>
              {{ 'returns.kpiDraft' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().Draft ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card inventory-kpi-card--success">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
              {{ 'returns.kpiPosted' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().Posted ?? '—' }}</span>
          </div>

          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-times-circle" aria-hidden="true"></i></span>
              {{ 'returns.kpiCancelled' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().Cancelled ?? '—' }}</span>
          </div>
        </div>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="returns().length"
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
            <p-iconfield class="return-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'returns.searchPlaceholder' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
              />
            </p-iconfield>

            <p-select
              [ngModel]="typeFilter()"
              (ngModelChange)="onTypeFilterChange($event)"
              [options]="typeOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'returns.allTypes' | translate"
            />

            <p-select
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusFilterChange($event)"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'returns.allStatuses' | translate"
            />
        </ng-container>

          <p-table [value]="returns()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'returns.type' | translate }}</th>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'common.quantity' | translate }}</th>
                <th>{{ 'returns.condition' | translate }}</th>
                <th>{{ 'returns.disposition' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="openDetail(row)" hisInventoryClickableRow (rowActivate)="openDetail(row)" class="return-list__row">
                <td>{{ row.number }}</td>
                <td>{{ 'returns.typeValue.' + row.returnType | translate }}</td>
                <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                <td>{{ row.quantity | number: '1.0-4' }}</td>
                <td>{{ 'returns.conditionValue.' + row.condition | translate }}</td>
                <td>
                  <p-tag
                    [severity]="dispositionSeverity(row.disposition)"
                    [value]="'returns.dispositionValue.' + row.disposition | translate"
                  />
                </td>
                <td>
                  <p-tag [severity]="statusSeverity(row.status)" [value]="'returns.statusValue.' + row.status | translate" />
                </td>
                <td class="return-list__row-actions" (click)="$event.stopPropagation()">
                  @if (row.status === 'Draft') {
                    @if (permissionService.hasPermission('inventory:returns:post')) {
                      <p-button
                        [text]="true"
                        [loading]="actingId() === row.id"
                        [label]="'returns.post' | translate"
                        (onClick)="post(row)"
                      />
                    }
                    @if (permissionService.hasPermission('inventory:returns:write')) {
                      <p-button
                        severity="danger"
                        [text]="true"
                        [label]="'common.cancel' | translate"
                        (onClick)="cancel(row)"
                      />
                    }
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="8">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-undo" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'returns.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'returns.emptySubtitle' | translate }}</p>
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
        [header]="'returns.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'returns.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="return-list__form">
          <label class="inventory-field" for="return-type">
            {{ 'returns.type' | translate }}
            <p-select
              inputId="return-type"
              formControlName="returnType"
              [options]="typeOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="return-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="return-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="return-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="return-warehouse"
              formControlName="warehouseId"
              [placeholder]="'common.warehousePlaceholder' | translate"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="return-quantity">
            {{ 'common.quantity' | translate }}
            <input id="return-quantity" pInputText type="number" min="0" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="return-condition">
            {{ 'returns.condition' | translate }}
            <p-select
              inputId="return-condition"
              formControlName="condition"
              [options]="conditionOptions()"
              optionLabel="label"
              optionValue="value"
              (onChange)="onConditionChange()"
            />
          </label>

          <label class="inventory-field" for="return-disposition">
            {{ 'returns.disposition' | translate }}
            <p-select
              inputId="return-disposition"
              formControlName="disposition"
              [options]="dispositionOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'returns.dispositionHint' | translate }}
          </p-message>

          <label class="inventory-field" for="return-reason">
            {{ 'requisitions58.reason' | translate }}
            <input id="return-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="return-source-ref">
            {{ 'returns.sourceDocument' | translate }}
            <input id="return-source-ref" pInputText formControlName="sourceDocumentReference" />
          </label>

          <label class="inventory-checkbox" for="return-post-now">
            <p-checkbox inputId="return-post-now" formControlName="postImmediately" [binary]="true" />
            {{ 'returns.postImmediately' | translate }}
          </label>
        </div>
      </his-inventory-form-dialog>
      `,
  styleUrl: './return-list.page.scss',
})
export class ReturnListPage {
  private readonly returnService = inject(ReturnService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly returns = signal<ReturnTransaction[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly search = signal('');
  protected readonly typeFilter = signal<ReturnType | null>(null);
  protected readonly statusFilter = signal<ReturnTransactionStatus | null>(null);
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

    const type = this.typeFilter();
    if (type) {
      chips.push(`${this.translate.instant('returns.type')}: ${this.translate.instant('returns.typeValue.' + type)}`);
    }

    const status = this.statusFilter();
    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('returns.statusValue.' + status)}`);
    }

    return chips;
  });

  protected readonly submitting = signal(false);
  protected readonly actingId = signal<string | null>(null);
  protected readonly creating = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    returnType: ['DepartmentToWarehouse' as ReturnType, [Validators.required]],
    itemId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    condition: ['SealedUnopened' as ReturnedCondition, [Validators.required]],
    disposition: ['ReturnToAvailable' as ReturnDisposition, [Validators.required]],
    reason: ['', [Validators.required, Validators.maxLength(512)]],
    sourceDocumentReference: [''],
    postImmediately: [false],
  });

  protected readonly typeOptions = computed(() =>
    RETURN_TYPES.map((value) => ({ value, label: this.translate.instant(`returns.typeValue.${value}`) })),
  );

  protected readonly conditionOptions = computed(() =>
    RETURNED_CONDITIONS.map((value) => ({ value, label: this.translate.instant(`returns.conditionValue.${value}`) })),
  );

  protected readonly dispositionOptions = computed(() =>
    RETURN_DISPOSITIONS.map((value) => ({ value, label: this.translate.instant(`returns.dispositionValue.${value}`) })),
  );

  protected readonly statusOptions = computed(() =>
    RETURN_STATUSES.map((value) => ({ value, label: this.translate.instant(`returns.statusValue.${value}`) })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  /** At-a-glance state, so the page opens with a summary rather than a raw table. */
  /**
   * Real totals per status, asked of the API rather than tallied from the rows on screen. Each was
   * previously a count of the loaded page dressed up as a total.
   */
  private readonly statusTotals = createStatusTotals<ReturnTransactionStatus>(
    ['Draft', 'Posted', 'Cancelled'],
    (status) => this.returnService.list(null, null, { status }),
  );

  protected readonly kpis = this.statusTotals.counts;

  private nextCursor: string | null = null;
  private searchDebounce: number | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/returns',
    name: 'returns',
    params: { search: this.search() || undefined, returnType: this.typeFilter() ?? undefined, status: this.statusFilter() ?? undefined },
  }));

  constructor() {
    this.load(true);
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }


  /** Rows open the full record; the action buttons stop propagation so they still act in place. */
  protected openDetail(row: { id: string }): void {
    this.router.navigate(['/returns', row.id]);
  }

  protected dispositionSeverity(disposition: ReturnDisposition): TagSeverity {
    return DISPOSITION_SEVERITY[disposition];
  }

  protected statusSeverity(status: ReturnTransactionStatus): TagSeverity {
    return status === 'Posted' ? 'success' : status === 'Cancelled' ? 'secondary' : 'info';
  }

  /** Keeps the form's default in step with the server's, so the two never disagree. */
  protected onConditionChange(): void {
    const condition = this.createForm.controls.condition.value;
    this.createForm.controls.disposition.setValue(defaultDispositionFor(condition));
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = window.setTimeout(() => this.load(true), 300);
  }

  protected onTypeFilterChange(value: ReturnType | null): void {
    this.typeFilter.set(value);
    this.load(true);
  }

  protected onStatusFilterChange(value: ReturnTransactionStatus | null): void {
    this.statusFilter.set(value);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openCreate(): void {
    this.createForm.reset({
      returnType: 'DepartmentToWarehouse',
      itemId: '',
      warehouseId: '',
      quantity: 1,
      condition: 'SealedUnopened',
      disposition: 'ReturnToAvailable',
      reason: '',
      sourceDocumentReference: '',
      postImmediately: false,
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

    this.returnService
      .create(
        {
          returnType: value.returnType,
          itemId: value.itemId,
          quantity: value.quantity ?? 0,
          warehouseId: value.warehouseId,
          reason: value.reason,
          condition: value.condition,
          disposition: value.disposition,
          stockLotId: null,
          stockSerialId: null,
          sourceTransactionId: null,
          sourceDocumentId: null,
          sourceDocumentReference: value.sourceDocumentReference || null,
          sourceLocationId: null,
          destinationLocationId: null,
          evidenceNote: null,
          postImmediately: value.postImmediately,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('returns.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('returns.createError'));
          this.submitting.set(false);
        },
      });
  }

  protected async post(row: ReturnTransaction): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('returns.postConfirmTitle'),
      message: this.translate.instant('returns.postConfirmMessage'),
      confirmLabel: this.translate.instant('returns.post'),
    });

    if (!confirmed) {
      return;
    }

    this.actingId.set(row.id);

    this.returnService.post(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('returns.postedToast'));
        this.actingId.set(null);
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('returns.postError'));
        this.actingId.set(null);
      },
    });
  }

  protected cancel(row: ReturnTransaction): void {
    this.returnService.cancel(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('returns.cancelledToast'));
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('returns.cancelError'));
      },
    });
  }

  protected clearFilters(): void {
    this.search.set('');
    this.typeFilter.set(null);
    this.statusFilter.set(null);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);
    if (reset) {
      this.nextCursor = null;
      this.returns.set([]);
      this.statusTotals.refresh();
    }

    this.loading.set(true);

    this.returnService
      .list(this.search() || null, this.nextCursor, { returnType: this.typeFilter(), status: this.statusFilter() })
      .subscribe({
        next: (page) => {
          this.returns.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('returns.loadError'));
          this.loading.set(false);
        },
      });
  }
}
