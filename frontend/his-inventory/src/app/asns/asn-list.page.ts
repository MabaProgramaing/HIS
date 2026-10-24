import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { PurchaseOrderSummary } from '../purchase-orders/purchase-order.models';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { ASN_STATUSES, AsnStatus, AsnSummary } from './asn.models';
import { AsnService } from './asn.service';
import { asnStatusSeverity, toDateOnly } from './asn.shared';

@Component({
  selector: 'his-inventory-asn-list-page',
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
    DatePickerModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.asns' | translate" [subtitle]="'asns.subtitle' | translate">
      @if (permissionService.hasPermission('inventory:asn:write')) {
        <p-button actions [label]="'asns.create' | translate" (onClick)="openCreate()" />
      }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="asns().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (retry)="load()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <p-iconfield class="asn-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'asns.searchPlaceholder' | translate"
              [attr.aria-label]="'asns.searchPlaceholder' | translate"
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
            [placeholder]="'asns.allStatuses' | translate"
          />
        </ng-container>

        <p-table [value]="asns()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
              <th>{{ 'goodsReceipts.list.purchaseOrder' | translate }}</th>
              <th>{{ 'common.supplier' | translate }}</th>
              <th>{{ 'common.warehouse' | translate }}</th>
              <th>{{ 'asns.expectedArrival' | translate }}</th>
              <th class="inventory-numeric">{{ 'asns.lines' | translate }}</th>
              <th class="inventory-numeric">{{ 'asns.announcedQuantity' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr (click)="openDetail(row)" hisInventoryClickableRow (rowActivate)="openDetail(row)" class="asn-list__row">
              <td class="inventory-identifier">{{ row.number }}</td>
              <td>{{ row.purchaseOrderNumber }}</td>
              <td>{{ row.supplierName }}</td>
              <td>{{ row.warehouseName }}</td>
              <td>{{ row.expectedArrivalDate }}</td>
              <td class="inventory-numeric">{{ row.lineCount }}</td>
              <td class="inventory-numeric">{{ row.totalAnnouncedQuantity | number: '1.0-4' }}</td>
              <td>
                <p-tag [severity]="statusSeverity(row.status)" [value]="'asns.statusValue.' + row.status | translate" />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="8">
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'asns.emptyTitle' | translate }}</p>
                  <p class="inventory-empty__subtitle">{{ 'asns.emptySubtitle' | translate }}</p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>
      </his-inventory-list-page>
    </his-inventory-page>

    <!-- Lines are added on the detail page, where the order's lines can be seen; the header alone is
         enough to open the notice, and a supplier's dispatch note usually arrives before its detail. -->
    <his-inventory-form-dialog
      [(visible)]="creating"
      [header]="'asns.create' | translate"
      [saving]="submitting()"
      [submitDisabled]="createForm.invalid"
      [error]="createError()"
      [submitLabel]="'asns.create' | translate"
      (submitted)="submitCreate()"
    >
      <div [formGroup]="createForm" class="asn-list__form">
        <label class="inventory-field" for="asn-po">
          {{ 'goodsReceipts.list.purchaseOrder' | translate }} <span aria-hidden="true">*</span>
          <p-select
            inputId="asn-po"
            formControlName="purchaseOrderId"
            [options]="purchaseOrderOptions()"
            optionLabel="label"
            optionValue="value"
            [filter]="true"
            filterBy="label"
            [placeholder]="'asns.purchaseOrderPlaceholder' | translate"
          />
        </label>

        <label class="inventory-field" for="asn-expected">
          {{ 'asns.expectedArrival' | translate }} <span aria-hidden="true">*</span>
          <p-datepicker inputId="asn-expected" formControlName="expectedArrivalDate" dateFormat="yy-mm-dd" [showIcon]="true" />
        </label>

        <div class="inventory-control-grid">
          <label class="inventory-field" for="asn-carrier">
            {{ 'asns.carrierReference' | translate }}
            <input id="asn-carrier" pInputText formControlName="carrierReference" [placeholder]="'asns.carrierReferencePlaceholder' | translate" />
          </label>
          <label class="inventory-field" for="asn-supplier-ref">
            {{ 'asns.supplierReference' | translate }}
            <input id="asn-supplier-ref" pInputText formControlName="supplierReference" [placeholder]="'asns.supplierReferencePlaceholder' | translate" />
          </label>
        </div>

        <label class="inventory-field" for="asn-notes">
          {{ 'common.notes' | translate }}
          <textarea id="asn-notes" pTextarea rows="2" formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate"></textarea>
        </label>
      </div>
    </his-inventory-form-dialog>
  `,
  styleUrl: './asn-list.page.scss',
})
export class AsnListPage {
  private readonly asnService = inject(AsnService);
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly asns = signal<AsnSummary[]>([]);
  protected readonly purchaseOrders = signal<PurchaseOrderSummary[]>([]);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<AsnStatus | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadError = signal<string | null>(null);

  protected readonly creating = signal(false);
  protected readonly submitting = signal(false);
  protected readonly createError = signal<string | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    purchaseOrderId: ['', [Validators.required]],
    expectedArrivalDate: [new Date(), [Validators.required]],
    carrierReference: ['', [Validators.maxLength(64)]],
    supplierReference: ['', [Validators.maxLength(64)]],
    notes: ['', [Validators.maxLength(1000)]],
  });

  protected readonly statusOptions = computed(() =>
    ASN_STATUSES.map((value) => ({ value, label: this.translate.instant(`asns.statusValue.${value}`) })),
  );

  /** Only orders the supplier has been given can have a shipment announced -- the same rule the API enforces. */
  protected readonly purchaseOrderOptions = computed(() =>
    this.purchaseOrders()
      .filter((po) => po.status === 'Approved' || po.status === 'PartiallyReceived')
      .map((po) => ({ value: po.id, label: `${po.number} — ${po.supplierName}` })),
  );

  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const status = this.statusFilter();

    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('asns.statusValue.' + status)}`);
    }

    return chips;
  });

  private searchDebounce: number | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/asns',
    name: 'asns',
    params: { status: this.statusFilter() ?? undefined, search: this.search() || undefined },
  }));

  constructor() {
    // A dashboard tile (HIS-061) arrives with the filter it promised in the URL.
    const status = inject(ActivatedRoute).snapshot.queryParamMap.get('status') as AsnStatus | null;
    if (status && ASN_STATUSES.includes(status)) {
      this.statusFilter.set(status);
    }
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.asnService.list({ status: this.statusFilter(), search: this.search() }).subscribe({
      next: (asns) => {
        this.asns.set(asns);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.loadError.set(this.translate.instant('asns.loadError'));
      },
    });
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = window.setTimeout(() => this.load(), 300);
  }

  protected onStatusFilterChange(value: AsnStatus | null): void {
    this.statusFilter.set(value);
    this.load();
  }

  protected clearFilters(): void {
    this.search.set('');
    this.statusFilter.set(null);
    this.load();
  }

  protected openDetail(row: { id: string }): void {
    this.router.navigate(['/asns', row.id]);
  }

  protected statusSeverity(status: AsnStatus) {
    return asnStatusSeverity(status);
  }

  protected openCreate(): void {
    this.createForm.reset({ purchaseOrderId: '', expectedArrivalDate: new Date(), carrierReference: '', supplierReference: '', notes: '' });
    this.createError.set(null);

    // Loaded on demand rather than at page load: the list is useful without it, and the orders
    // eligible for a notice are a small subset of a long history.
    if (this.purchaseOrders().length === 0) {
      this.purchaseOrderService.list(null, null).subscribe((page) => this.purchaseOrders.set([...page.items]));
    }

    this.creating.set(true);
  }

  protected submitCreate(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.submitting.set(true);
    this.createError.set(null);

    this.asnService
      .create(
        {
          purchaseOrderId: value.purchaseOrderId,
          expectedArrivalDate: toDateOnly(value.expectedArrivalDate),
          carrierReference: value.carrierReference || null,
          supplierReference: value.supplierReference || null,
          notes: value.notes || null,
          lines: [],
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: ({ id }) => {
          this.submitting.set(false);
          this.creating.set(false);
          this.toastService.success(this.translate.instant('asns.created'));
          this.router.navigate(['/asns', id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.submitting.set(false);
          this.createError.set(error.error?.detail ?? this.translate.instant('asns.createError'));
        },
      });
  }
}
