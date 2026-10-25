import { Router } from '@angular/router';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  CONSIGNMENT_MODELS,
  CONSIGNMENT_STATUSES,
  CONSUMPTION_STATUSES,
  ConsignmentAgreement,
  ConsignmentAgreementStatus,
  ConsignmentConsumption,
  ConsignmentModel,
  ConsignmentReplenishment,
  ConsumedConsignmentStatus,
} from './consignment.models';
import { ConsignmentService } from './consignment.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const AGREEMENT_SEVERITY: Record<ConsignmentAgreementStatus, TagSeverity> = {
  Draft: 'secondary',
  Active: 'success',
  Suspended: 'warn',
  Expired: 'secondary',
  Terminated: 'secondary',
};

const CONSUMPTION_SEVERITY: Record<ConsumedConsignmentStatus, TagSeverity> = {
  PendingSettlement: 'warn',
  Invoiced: 'info',
  Settled: 'success',
  Disputed: 'danger',
};

@Component({
  selector: 'his-inventory-consignment-list-page',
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
    DatePickerModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  // DatePipe, DecimalPipe and LocalizedNamePipe are also used from the columns' cell callbacks.
  providers: [DatePipe, DecimalPipe, LocalizedNamePipe],
  template: `
    <his-inventory-page [title]="'nav.consignment' | translate"
      [subtitle]="'consignment.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:consignment:write')) {
            <p-button
          actions [label]="'consignment.create' | translate" (onClick)="openCreate()" />
          }

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="agreements">{{ 'consignment.agreements' | translate }}</p-tab>
            <p-tab value="consumptions">{{ 'consignment.consumptions' | translate }}</p-tab>
            <p-tab value="replenishment">{{ 'consignment.replenishment' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="agreements">
              <div class="consignment__filters">
                <p-iconfield class="consignment__search">
                  <p-inputicon styleClass="pi pi-search" />
                  <input
                    pInputText
                    [placeholder]="'consignment.searchPlaceholder' | translate"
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
                  [placeholder]="'consignment.allStatuses' | translate"
                />

                <p-select
                  [ngModel]="modelFilter()"
                  (ngModelChange)="onModelFilterChange($event)"
                  [options]="modelOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'consignment.allModels' | translate"
                />
              </div>

              @if (loadError(); as error) {
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ error }}</p>
                  <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="reload()" />
                </div>
              } @else {
                <gl-data-table
                  [items]="agreements()"
                  [columns]="agreementColumns()"
                  [loading]="loading()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [clickableRows]="true"
                  (rowClick)="openDetail($event)"
                  [rowActions]="agreementRowActions()"
                >
                  <ng-template glCell="number" let-row>
                    {{ row.number }}
                    @if (row.externalReference) {
                      <span class="consignment__external">{{ row.externalReference }}</span>
                    }
                  </ng-template>
                  <ng-template glCell="status" let-row>
                    <p-tag
                      [severity]="agreementSeverity(row.status)"
                      [value]="'consignment.statusValue.' + row.status | translate"
                    />
                  </ng-template>
                </gl-data-table>
              }

              @if (hasMore()) {
                <div class="consignment__load-more">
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

            <p-tabpanel value="consumptions">
              <div class="consignment__filters">
                <p-select
                  [ngModel]="consumptionStatusFilter()"
                  (ngModelChange)="onConsumptionStatusChange($event)"
                  [options]="consumptionStatusOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'consignment.allStatuses' | translate"
                />
              </div>

              <p class="consignment__hint">{{ 'consignment.consumptionHint' | translate }}</p>

              @if (consumptionsError(); as error) {
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ error }}</p>
                  <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="reloadConsumptions()" />
                </div>
              } @else {
                <gl-data-table
                  [items]="consumptions()"
                  [columns]="consumptionColumns()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [rowActions]="consumptionRowActions()"
                >
                  <ng-template glCell="status" let-row>
                    <p-tag
                      [severity]="consumptionSeverity(row.status)"
                      [value]="'consignment.consumptionStatusValue.' + row.status | translate"
                    />
                  </ng-template>
                </gl-data-table>
              }
            </p-tabpanel>

            <p-tabpanel value="replenishment">
              <p class="consignment__hint">{{ 'consignment.replenishmentHint' | translate }}</p>

              @if (replenishmentError(); as error) {
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ error }}</p>
                  <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="reloadReplenishment()" />
                </div>
              } @else {
                <gl-data-table
                  [items]="replenishment()"
                  [columns]="replenishmentColumns()"
                  [lazy]="false"
                  [rowKey]="'itemId'"
                >
                  <ng-template glCell="suggestedQuantity" let-row>
                    <strong>{{ row.suggestedQuantity | number: '1.0-4' }}</strong>
                  </ng-template>
                </gl-data-table>
              }
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>

      <his-inventory-form-dialog
        [visible]="creating()"
        (visibleChange)="onCreateDialogVisibleChange($event)"
        [header]="'consignment.createDialogTitle' | translate"
        [saving]="submitting()"
        [submitDisabled]="createForm.invalid"
        [submitLabel]="'consignment.create' | translate"
        (submitted)="submitCreate()"
        (cancelled)="closeCreateDialog()"
      >
        <div [formGroup]="createForm" class="consignment__form">
          <label class="inventory-field" for="csg-supplier">
            {{ 'common.supplier' | translate }}
            <p-select
              inputId="csg-supplier"
              formControlName="supplierId"
              [placeholder]="'common.supplierPlaceholder' | translate"
              [options]="supplierOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>

          <label class="inventory-field" for="csg-warehouse">
            {{ 'common.warehouse' | translate }}
            <p-select
              inputId="csg-warehouse"
              formControlName="warehouseId"
              [placeholder]="'common.warehousePlaceholder' | translate"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="csg-model">
            {{ 'consignment.model' | translate }}
            <p-select
              inputId="csg-model"
              formControlName="model"
              [options]="modelOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>

          <label class="inventory-field" for="csg-from">
            {{ 'consignment.effectiveFrom' | translate }}
            <p-datepicker inputId="csg-from" formControlName="effectiveFrom" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>

          <label class="inventory-field" for="csg-to">
            {{ 'consignment.effectiveTo' | translate }}
            <p-datepicker inputId="csg-to" formControlName="effectiveTo" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" [showIcon]="true" [showClear]="true" />
          </label>

          <label class="inventory-field" for="csg-settlement">
            {{ 'consignment.settlementDays' | translate }}
            <input id="csg-settlement" pInputText type="number" min="0" formControlName="settlementDays" />
          </label>

          <label class="inventory-field" for="csg-external">
            {{ 'recalls.externalReference' | translate }}
            <input id="csg-external" pInputText formControlName="externalReference" />
          </label>

          <p-message severity="info" [closable]="false">
            {{ 'consignment.createHint' | translate }}
          </p-message>
        </div>
      </his-inventory-form-dialog>


      <his-inventory-form-dialog
        [visible]="invoicing() !== null"
        (visibleChange)="onInvoiceDialogVisibleChange($event)"
        [header]="'consignment.invoiceDialogTitle' | translate"
        [submitDisabled]="invoiceForm.invalid"
        [submitLabel]="'consignment.invoice' | translate"
        (submitted)="submitInvoice()"
        (cancelled)="closeInvoiceDialog()"
      >
        <div [formGroup]="invoiceForm" class="consignment__form">
          <label class="inventory-field" for="csg-invoice-ref">
            {{ 'consignment.invoiceReference' | translate }}
            <input id="csg-invoice-ref" pInputText formControlName="supplierInvoiceReference" />
          </label>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [visible]="disputing() !== null"
        (visibleChange)="onDisputeDialogVisibleChange($event)"
        [header]="'consignment.disputeDialogTitle' | translate"
        [submitDisabled]="disputeForm.invalid"
        [submitLabel]="'consignment.dispute' | translate"
        (submitted)="submitDispute()"
        (cancelled)="closeDisputeDialog()"
      >
        <div [formGroup]="disputeForm" class="consignment__form">
          <p-message severity="warn" [closable]="false">
            {{ 'consignment.disputeHint' | translate }}
          </p-message>

          <label class="inventory-field" for="csg-dispute-reason">
            {{ 'requisitions58.reason' | translate }}
            <input id="csg-dispute-reason" pInputText formControlName="reason" [placeholder]="'common.reasonPlaceholder' | translate" />
          </label>
        </div>
      </his-inventory-form-dialog>
      `,
  styleUrl: './consignment-list.page.scss',
})
export class ConsignmentListPage {
  private readonly consignmentService = inject(ConsignmentService);
  private readonly itemService = inject(ItemService);
  private readonly supplierService = inject(SupplierService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly datePipe = inject(DatePipe);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly localizedName = inject(LocalizedNamePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly agreementColumns = computed<DataTableColumn<ConsignmentAgreement>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      {
        key: 'supplier',
        header: this.translate.instant('common.supplier'),
        cell: (row) => this.localizedName.transform(row.supplierName, row.supplierArabicName),
      },
      { key: 'model', header: this.translate.instant('consignment.model'), cell: (row) => this.translate.instant('consignment.modelValue.' + row.model) },
      { key: 'lineCount', header: this.translate.instant('consignment.items') },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly agreementRowActions = computed<DataTableRowAction<ConsignmentAgreement>[]>(() => {
    this.translate.currentLang();
    const canWrite = this.permissionService.hasPermission('inventory:consignment:write');
    return [
      {
        icon: 'pi pi-play',
        label: this.translate.instant('consignment.activate'),
        visible: (row) => canWrite && (row.status === 'Draft' || row.status === 'Suspended'),
        onClick: (row) => this.activate(row),
      },
      {
        icon: 'pi pi-pause',
        label: this.translate.instant('consignment.suspend'),
        visible: (row) => canWrite && row.status === 'Active',
        onClick: (row) => this.suspend(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('consignment.terminate'),
        severity: 'danger',
        visible: (row) => canWrite && row.status === 'Active',
        onClick: (row) => this.terminate(row),
      },
    ];
  });

  protected readonly consumptionColumns = computed<DataTableColumn<ConsignmentConsumption>[]>(() => {
    this.translate.currentLang();
    return [
      {
        key: 'item',
        header: this.translate.instant('common.item'),
        alwaysVisible: true,
        cell: (row) => `${row.itemCode} — ${this.localizedName.transform(row.itemName, row.itemArabicName)}`,
      },
      { key: 'lotNumber', header: this.translate.instant('recalls.lotNumber'), cell: (row) => row.lotNumber ?? '—' },
      { key: 'quantity', header: this.translate.instant('common.quantity'), cell: (row) => this.decimalPipe.transform(row.quantity, '1.0-4') ?? '' },
      {
        key: 'value',
        header: this.translate.instant('consignment.value'),
        cell: (row) => `${this.decimalPipe.transform(row.totalValue, '1.2-2')} ${row.currencyCode}`,
      },
      {
        key: 'consumedAt',
        header: this.translate.instant('recalls.consumedAt'),
        cell: (row) => this.datePipe.transform(row.consumedAt, 'short') ?? '',
      },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly consumptionRowActions = computed<DataTableRowAction<ConsignmentConsumption>[]>(() => {
    this.translate.currentLang();
    const canSettle = this.permissionService.hasPermission('inventory:consignment:settle');
    return [
      {
        icon: 'pi pi-file-edit',
        label: this.translate.instant('consignment.invoice'),
        visible: (row) => canSettle && (row.status === 'PendingSettlement' || row.status === 'Disputed'),
        onClick: (row) => this.openInvoice(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('consignment.settle'),
        visible: (row) => canSettle && row.status === 'Invoiced',
        onClick: (row) => this.settle(row),
      },
      {
        icon: 'pi pi-exclamation-triangle',
        label: this.translate.instant('consignment.dispute'),
        severity: 'danger',
        visible: (row) => canSettle && row.status !== 'Settled' && row.status !== 'Disputed',
        onClick: (row) => this.openDispute(row),
      },
    ];
  });

  protected readonly replenishmentColumns = computed<DataTableColumn<ConsignmentReplenishment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'agreementNumber', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      { key: 'item', header: this.translate.instant('common.item'), cell: (row) => `${row.itemCode} — ${row.itemName}` },
      {
        key: 'quantityOnShelf',
        header: this.translate.instant('consignment.onShelf'),
        cell: (row) => this.decimalPipe.transform(row.quantityOnShelf, '1.0-4') ?? '',
      },
      {
        key: 'reorderPoint',
        header: this.translate.instant('consignment.reorderPoint'),
        cell: (row) => (row.reorderPoint !== null ? String(row.reorderPoint) : '—'),
      },
      { key: 'suggestedQuantity', header: this.translate.instant('consignment.suggested') },
    ];
  });

  protected readonly agreements = signal<ConsignmentAgreement[]>([]);
  protected readonly consumptions = signal<ConsignmentConsumption[]>([]);
  protected readonly replenishment = signal<ConsignmentReplenishment[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly activeTab = signal<string>('agreements');
  protected readonly search = signal('');
  protected readonly statusFilter = signal<ConsignmentAgreementStatus | null>(null);
  protected readonly modelFilter = signal<ConsignmentModel | null>(null);
  protected readonly consumptionStatusFilter = signal<ConsumedConsignmentStatus | null>(null);
  protected readonly loading = signal(false);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  /** The other two tabs load independently, so a failure on one must not blank the others. */
  protected readonly consumptionsError = signal<string | null>(null);
  protected readonly replenishmentError = signal<string | null>(null);

  protected readonly hasMore = signal(false);
  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);
  protected readonly invoicing = signal<ConsignmentConsumption | null>(null);
  protected readonly disputing = signal<ConsignmentConsumption | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    supplierId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    model: ['Consignment' as ConsignmentModel, [Validators.required]],
    effectiveFrom: [new Date(), [Validators.required]],
    effectiveTo: [null as Date | null],
    settlementDays: [30 as number | null],
    externalReference: [''],
  });


  protected readonly invoiceForm = this.formBuilder.nonNullable.group({
    supplierInvoiceReference: ['', [Validators.required]],
  });

  protected readonly disputeForm = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required]],
  });

  protected readonly modelOptions = computed(() =>
    CONSIGNMENT_MODELS.map((value) => ({ value, label: this.translate.instant(`consignment.modelValue.${value}`) })),
  );

  protected readonly statusOptions = computed(() =>
    CONSIGNMENT_STATUSES.map((value) => ({ value, label: this.translate.instant(`consignment.statusValue.${value}`) })),
  );

  protected readonly consumptionStatusOptions = computed(() =>
    CONSUMPTION_STATUSES.map((value) => ({
      value,
      label: this.translate.instant(`consignment.consumptionStatusValue.${value}`),
    })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  protected readonly supplierOptions = computed(() =>
    this.suppliers().map((supplier) => ({ value: supplier.id, label: supplier.name })),
  );

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((warehouse) => ({ value: warehouse.id, label: warehouse.name })),
  );

  private nextCursor: string | null = null;
  private searchDebounce: number | undefined;

  constructor() {
    this.loadAgreements(true);
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
    this.supplierService.list().subscribe((suppliers) => this.suppliers.set([...suppliers]));
  }


  /** Rows open the full record; the action buttons stop propagation so they still act in place. */
  protected openDetail(row: { id: string }): void {
    this.router.navigate(['/consignment', row.id]);
  }

  protected agreementSeverity(status: ConsignmentAgreementStatus): TagSeverity {
    return AGREEMENT_SEVERITY[status];
  }

  protected consumptionSeverity(status: ConsumedConsignmentStatus): TagSeverity {
    return CONSUMPTION_SEVERITY[status];
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'agreements');
    this.activeTab.set(tab);

    if (tab === 'consumptions') {
      this.loadConsumptions();
    } else if (tab === 'replenishment') {
      this.loadReplenishment();
    }
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = window.setTimeout(() => this.loadAgreements(true), 300);
  }

  protected onStatusFilterChange(value: ConsignmentAgreementStatus | null): void {
    this.statusFilter.set(value);
    this.loadAgreements(true);
  }

  protected onModelFilterChange(value: ConsignmentModel | null): void {
    this.modelFilter.set(value);
    this.loadAgreements(true);
  }

  protected onConsumptionStatusChange(value: ConsumedConsignmentStatus | null): void {
    this.consumptionStatusFilter.set(value);
    this.loadConsumptions();
  }

  protected loadMore(): void {
    this.loadAgreements(false);
  }

  protected openCreate(): void {
    this.createForm.reset({
      supplierId: '',
      warehouseId: '',
      model: 'Consignment',
      effectiveFrom: new Date(),
      effectiveTo: null,
      settlementDays: 30,
      externalReference: '',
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

    this.consignmentService
      .createAgreement(
        {
          supplierId: value.supplierId,
          warehouseId: value.warehouseId,
          model: value.model,
          effectiveFrom: this.toDateOnly(value.effectiveFrom),
          effectiveTo: value.effectiveTo ? this.toDateOnly(value.effectiveTo) : null,
          externalReference: value.externalReference || null,
          settlementDays: value.settlementDays,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.createdToast'));
          this.submitting.set(false);
          this.closeCreateDialog();
          this.loadAgreements(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.createError'));
          this.submitting.set(false);
        },
      });
  }





  protected activate(row: ConsignmentAgreement): void {
    this.act(
      this.consignmentService.activate(row.id, crypto.randomUUID()),
      'consignment.activatedToast',
      'consignment.activateError',
    );
  }

  protected suspend(row: ConsignmentAgreement): void {
    this.act(
      this.consignmentService.suspend(row.id, crypto.randomUUID()),
      'consignment.suspendedToast',
      'consignment.suspendError',
    );
  }

  protected async terminate(row: ConsignmentAgreement): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('consignment.terminateConfirmTitle'),
      message: this.translate.instant('consignment.terminateConfirmMessage'),
      confirmLabel: this.translate.instant('consignment.terminate'),
    });

    if (!confirmed) {
      return;
    }

    this.act(
      this.consignmentService.terminate(row.id, null, crypto.randomUUID()),
      'consignment.terminatedToast',
      'consignment.terminateError',
    );
  }

  protected openInvoice(row: ConsignmentConsumption): void {
    this.invoiceForm.reset({ supplierInvoiceReference: '' });
    this.invoicing.set(row);
  }

  protected closeInvoiceDialog(): void {
    this.invoicing.set(null);
  }

  protected onInvoiceDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeInvoiceDialog();
    }
  }

  protected submitInvoice(): void {
    const row = this.invoicing();
    if (!row || this.invoiceForm.invalid) {
      return;
    }

    this.consignmentService
      .invoiceConsumption(row.id, this.invoiceForm.getRawValue().supplierInvoiceReference, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.invoicedToast'));
          this.closeInvoiceDialog();
          this.loadConsumptions();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.invoiceError'));
        },
      });
  }

  protected settle(row: ConsignmentConsumption): void {
    this.consignmentService.settleConsumption(row.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('consignment.settledToast'));
        this.loadConsumptions();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.settleError'));
      },
    });
  }

  protected openDispute(row: ConsignmentConsumption): void {
    this.disputeForm.reset({ reason: '' });
    this.disputing.set(row);
  }

  protected closeDisputeDialog(): void {
    this.disputing.set(null);
  }

  protected onDisputeDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeDisputeDialog();
    }
  }

  protected submitDispute(): void {
    const row = this.disputing();
    if (!row || this.disputeForm.invalid) {
      return;
    }

    this.consignmentService
      .disputeConsumption(row.id, this.disputeForm.getRawValue().reason, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consignment.disputedToast'));
          this.closeDisputeDialog();
          this.loadConsumptions();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consignment.disputeError'));
        },
      });
  }

  private act(action: ReturnType<ConsignmentService['activate']>, successKey: string, errorKey: string): void {
    action.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.loadAgreements(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant(errorKey));
      },
    });
  }


  protected reload(): void {
    this.loadAgreements(true);
  }

  protected reloadConsumptions(): void {
    this.loadConsumptions();
  }

  private loadConsumptions(): void {
    this.consumptionsError.set(null);

    this.consignmentService.listConsumptions(null, null, this.consumptionStatusFilter()).subscribe({
      next: (page) => this.consumptions.set([...page.items]),
      error: () => this.consumptionsError.set(this.translate.instant('consignment.loadError')),
    });
  }

  protected reloadReplenishment(): void {
    this.loadReplenishment();
  }

  private loadReplenishment(): void {
    this.replenishmentError.set(null);

    this.consignmentService.getReplenishment(null).subscribe({
      next: (rows) => this.replenishment.set([...rows]),
      error: () => this.replenishmentError.set(this.translate.instant('consignment.loadError')),
    });
  }

  /**
   * Calendar date in the local zone, as the API takes it. toISOString() would shift a late-evening
   * pick to the next day in UTC.
   */
  private toDateOnly(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');

    return `${year}-${month}-${day}`;
  }

  private loadAgreements(reset: boolean): void {
    this.loadError.set(null);
    if (reset) {
      this.nextCursor = null;
      this.agreements.set([]);
    }

    this.loading.set(true);

    this.consignmentService
      .listAgreements(this.search() || null, this.nextCursor, {
        status: this.statusFilter(),
        model: this.modelFilter(),
      })
      .subscribe({
        next: (page) => {
          this.agreements.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('consignment.loadError'));
          this.loading.set(false);
        },
      });
  }
}
