import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import {LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  DepartmentRequisitionPriority,
  DepartmentRequisitionStatus,
  DepartmentRequisitionSummary,
  REQUISITION_PRIORITIES,
  REQUISITION_STATUSES,
} from './distribution.models';
import { DepartmentRequisitionService } from './distribution.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<DepartmentRequisitionStatus, TagSeverity> = {
  Draft: 'secondary',
  Requested: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'info',
  Picking: 'info',
  Issued: 'info',
  InTransit: 'warn',
  Received: 'success',
  Closed: 'success',
  Rejected: 'danger',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-requisition-list-page',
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
    DatePickerModule,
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
    <his-inventory-page [title]="'nav.departmentRequisitions' | translate"
      [subtitle]="'requisitions58.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:department-requisitions:write')) {
            <p-button
          actions [label]="'requisitions58.create' | translate" (onClick)="openCreate()" />
          }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="requisitions().length"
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
            <p-iconfield class="requisition-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'requisitions58.searchPlaceholder' | translate"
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
              [placeholder]="'requisitions58.allStatuses' | translate"
            />

            <label class="inventory-checkbox" for="requisition-backordered">
              <p-checkbox
                inputId="requisition-backordered"
                [binary]="true"
                [ngModel]="backorderedOnly()"
                (ngModelChange)="onBackorderedChange($event)"
              />
              {{ 'requisitions58.backorderedOnly' | translate }}
            </label>
        </ng-container>

          <p-table [value]="requisitions()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'requisitions58.requesting' | translate }}</th>
                <th>{{ 'requisitions58.supplying' | translate }}</th>
                <th>{{ 'requisitions58.priority' | translate }}</th>
                <th>{{ 'requisitions58.neededBy' | translate }}</th>
                <th>{{ 'requisitions58.requested' | translate }}</th>
                <th>{{ 'requisitions58.outstanding' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="open(row)" hisInventoryClickableRow (rowActivate)="open(row)" class="requisition-list__row">
                <td>{{ row.number }}</td>
                <td>{{ row.requestingWarehouseName | localizedName: row.requestingWarehouseArabicName }}</td>
                <td>{{ row.supplyingWarehouseName | localizedName: row.supplyingWarehouseArabicName }}</td>
                <td>{{ 'requisitions58.priorityValue.' + row.priority | translate }}</td>
                <td>{{ row.neededByDate || '—' }}</td>
                <td>{{ row.totalRequestedQuantity | number: '1.0-4' }}</td>
                <td>
                  @if (row.hasBackorder) {
                    <p-tag severity="warn" [value]="row.totalOutstandingQuantity" />
                  } @else {
                    —
                  }
                </td>
                <td>
                  <p-tag [severity]="severity(row.status)" [value]="'requisitions58.statusValue.' + row.status | translate" />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="8">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'requisitions58.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'requisitions58.emptySubtitle' | translate }}</p>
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
        [header]="'requisitions58.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'requisitions58.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="requisition-list__form">
          <label class="inventory-field" for="requisition-requesting">
            {{ 'requisitions58.requesting' | translate }}
            <p-select
              inputId="requisition-requesting"
              formControlName="requestingWarehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="requisition-supplying">
            {{ 'requisitions58.supplying' | translate }}
            <p-select
              inputId="requisition-supplying"
              formControlName="supplyingWarehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="requisition-item">
            {{ 'common.item' | translate }}
            <p-select
              inputId="requisition-item"
              formControlName="itemId"
              [placeholder]="'common.itemPlaceholder' | translate"
              [options]="itemOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="requisition-quantity">
            {{ 'common.quantity' | translate }}
            <input id="requisition-quantity" pInputText type="number" min="0" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="requisition-priority">
            {{ 'requisitions58.priority' | translate }}
            <p-select
              inputId="requisition-priority"
              formControlName="priority"
              [placeholder]="'common.choosePlaceholder' | translate"
              [options]="priorityOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="requisition-needed-by">
            {{ 'requisitions58.neededBy' | translate }}
            <p-datepicker inputId="requisition-needed-by" formControlName="neededByDate" dateFormat="yy-mm-dd" />
          </label>

          <label class="inventory-field" for="requisition-cost-centre">
            {{ 'requisitions58.costCentre' | translate }}
            <input id="requisition-cost-centre" pInputText formControlName="costCenterReference" />
          </label>
        </div>
      </his-inventory-form-dialog>
      `,
  styleUrl: './requisition-list.page.scss',
})
export class RequisitionListPage {
  private readonly requisitionService = inject(DepartmentRequisitionService);
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisitions = signal<DepartmentRequisitionSummary[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly search = signal('');
  protected readonly statusFilter = signal<DepartmentRequisitionStatus | null>(null);
  protected readonly backorderedOnly = signal(false);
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
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('requisitions58.statusValue.' + status)}`);
    }

    return chips;
  });

  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);

  /**
   * One line at creation time. A requisition can carry many, but the common ward case is a single
   * item; more lines are added from the detail page rather than crowding this dialog.
   */
  protected readonly createForm = this.formBuilder.nonNullable.group({
    requestingWarehouseId: ['', [Validators.required]],
    supplyingWarehouseId: ['', [Validators.required]],
    itemId: ['', [Validators.required]],
    quantity: [1 as number | null, [Validators.required, Validators.min(0.0001)]],
    priority: ['Routine' as DepartmentRequisitionPriority, [Validators.required]],
    neededByDate: this.formBuilder.control<Date | null>(null),
    costCenterReference: [''],
  });

  protected readonly statusOptions = computed(() =>
    REQUISITION_STATUSES.map((value) => ({ value, label: this.translate.instant(`requisitions58.statusValue.${value}`) })),
  );

  protected readonly priorityOptions = computed(() =>
    REQUISITION_PRIORITIES.map((value) => ({ value, label: this.translate.instant(`requisitions58.priorityValue.${value}`) })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/department-requisitions',
    name: 'department-requisitions',
    params: { search: this.search() || undefined, status: this.statusFilter() ?? undefined, backorderedOnly: this.backorderedOnly() || undefined },
  }));

  constructor() {
    this.load(true);
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
  }

  protected severity(status: DepartmentRequisitionStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected onStatusFilterChange(status: DepartmentRequisitionStatus | null): void {
    this.statusFilter.set(status);
    this.load(true);
  }

  protected onBackorderedChange(value: boolean): void {
    this.backorderedOnly.set(value);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(row: DepartmentRequisitionSummary): void {
    this.router.navigate(['/department-requisitions', row.id]);
  }

  protected openCreate(): void {
    this.createForm.reset({
      requestingWarehouseId: '',
      supplyingWarehouseId: '',
      itemId: '',
      quantity: 1,
      priority: 'Routine',
      neededByDate: null,
      costCenterReference: '',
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

    this.requisitionService
      .create(
        {
          requestingWarehouseId: value.requestingWarehouseId,
          supplyingWarehouseId: value.supplyingWarehouseId,
          lines: [{ itemId: value.itemId, requestedQuantity: value.quantity ?? 0, note: null }],
          priority: value.priority,
          neededByDate: value.neededByDate ? this.toDateOnlyString(value.neededByDate) : null,
          patientReferenceId: null,
          procedureReferenceId: null,
          costCenterReference: value.costCenterReference || null,
          destinationLocationId: null,
          notes: null,
          submitImmediately: true,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('requisitions58.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions58.createError'));
          this.submitting.set(false);
        },
      });
  }

  private toDateOnlyString(date: Date): string {
    const month = `${date.getMonth() + 1}`.padStart(2, '0');
    const day = `${date.getDate()}`.padStart(2, '0');

    return `${date.getFullYear()}-${month}-${day}`;
  }

  protected clearFilters(): void {
    this.search.set('');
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
      this.requisitions.set([]);
    }

    this.loading.set(true);

    this.requisitionService
      .list(this.search() || null, this.nextCursor, {
        status: this.statusFilter(),
        backorderedOnly: this.backorderedOnly() || null,
      })
      .subscribe({
        next: (page) => {
          this.requisitions.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('requisitions58.loadError'));
          this.loading.set(false);
        },
      });
  }
}
