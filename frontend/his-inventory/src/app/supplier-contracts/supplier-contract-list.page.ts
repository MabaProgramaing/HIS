import { Router } from '@angular/router';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { CURRENCY_OPTIONS, DEFAULT_CURRENCY } from '../shared/currencies';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { PriceVarianceLine, SupplierContract, SupplierContractStatus } from './supplier-contract.models';
import { SupplierContractService } from './supplier-contract.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<SupplierContractStatus, TagSeverity> = {
  Draft: 'secondary',
  Active: 'success',
  Terminated: 'secondary',
};

@Component({
  selector: 'his-inventory-supplier-contract-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryFormDialogComponent,
    FormsModule,
    ReactiveFormsModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePickerModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DecimalPipe and LocalizedNamePipe are also used from the columns' cell callbacks (not only the template).
  providers: [DecimalPipe, LocalizedNamePipe],
  template: `
    <his-inventory-page [title]="'nav.supplierContracts' | translate"
      [subtitle]="'supplierContracts.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:contracts:write')) {
            <p-button
          actions [label]="'supplierContracts.create' | translate" icon="pi pi-plus" (onClick)="openCreate()" />
          }

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
          <p-tablist>
            <p-tab value="contracts">{{ 'supplierContracts.tabContracts' | translate }}</p-tab>
            <p-tab value="variances">{{ 'supplierContracts.tabVariances' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="contracts">
              <div class="contracts__filters">
                <div class="inventory-field">
                  <label for="contract-supplier">{{ 'common.supplier' | translate }}</label>
                  <p-select
                    inputId="contract-supplier"
                    [options]="supplierOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="supplierId()"
                    (ngModelChange)="onSupplierChange($event)"
                    [placeholder]="'supplierContracts.allSuppliers' | translate"
                  />
                </div>

                <div class="inventory-field">
                  <label for="contract-status">{{ 'common.status' | translate }}</label>
                  <p-select
                    inputId="contract-status"
                    [options]="statusOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="status()"
                    (ngModelChange)="onStatusChange($event)"
                    [placeholder]="'supplierContracts.allStatuses' | translate"
                  />
                </div>

                <div class="inventory-checkbox">
                  <p-checkbox inputId="contract-active" [binary]="true" [ngModel]="activeOnly()" (ngModelChange)="onActiveOnlyChange($event)" />
                  <label for="contract-active">{{ 'supplierContracts.inForceToday' | translate }}</label>
                </div>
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
                <gl-data-table
                  [items]="contracts()"
                  [columns]="contractColumns()"
                  [loading]="loading()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [clickableRows]="true"
                  (rowClick)="open($event)"
                >
                  <ng-template glCell="number" let-row>
                    <span class="contracts__code">{{ row.contractNumber }}</span>
                    <span class="contracts__muted">{{ row.currencyCode }}</span>
                  </ng-template>
                  <ng-template glCell="effectivePeriod" let-row>
                    {{ row.effectiveFrom | date: 'mediumDate' }}
                    @if (row.effectiveTo) {
                      — {{ row.effectiveTo | date: 'mediumDate' }}
                    } @else {
                      <span class="contracts__muted">{{ 'supplierContracts.openEnded' | translate }}</span>
                    }
                  </ng-template>
                  <ng-template glCell="status" let-row>
                    <p-tag [severity]="statusSeverity(row.status)" [value]="'supplierContracts.status.' + row.status | translate" />
                    @if (row.status === 'Active' && !row.isActiveToday) {
                      <p-tag severity="secondary" [value]="'supplierContracts.lapsed' | translate" />
                    }
                  </ng-template>
                </gl-data-table>
              }
            </p-tabpanel>

            <p-tabpanel value="variances">
              <p-message severity="info" [closable]="false">
                {{ 'supplierContracts.varianceExplainer' | translate }}
              </p-message>

              <gl-data-table
                [items]="variances()"
                [columns]="varianceColumns()"
                [loading]="loadingVariances()"
                [lazy]="false"
                [rowKey]="'purchaseOrderLineId'"
              >
                <ng-template glCell="purchaseOrder" let-row>
                  <span class="contracts__code">{{ row.purchaseOrderNumber }}</span>
                  <span class="contracts__muted">{{ row.createdAt | date: 'mediumDate' }}</span>
                </ng-template>
                <ng-template glCell="item" let-row>
                  <span class="contracts__code">{{ row.itemCode }}</span>
                  <span class="contracts__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                </ng-template>
                <ng-template glCell="variance" let-row>
                  <span
                    [class.contracts__variance--over]="row.variancePercent > 0"
                    [class.contracts__variance--under]="row.variancePercent < 0"
                  >
                    {{ row.variancePercent > 0 ? '+' : '' }}{{ row.variancePercent | number: '1.1-2' }}%
                  </span>
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </his-inventory-page>
    
    <his-inventory-form-dialog
      [visible]="createVisible()"
      (visibleChange)="createVisible.set($event)"
      [header]="'supplierContracts.create' | translate"
      [submitDisabled]="form.invalid || saving()"
      (submitted)="submit()"
      (cancelled)="createVisible.set(false)"
    >
      <div [formGroup]="form" class="contracts__form">
        <div class="inventory-field">
          <label for="new-number">{{ 'supplierContracts.number' | translate }}</label>
          <input id="new-number" pInputText formControlName="contractNumber" />
        </div>

        <div class="inventory-field">
          <label for="new-supplier">{{ 'common.supplier' | translate }}</label>
          <p-select
            inputId="new-supplier"
            [options]="supplierChoices()"
            optionLabel="label"
            optionValue="value"
            formControlName="supplierId"
            [placeholder]="'common.supplierPlaceholder' | translate"
          />
        </div>

        <div class="inventory-field">
          <label for="new-currency">{{ 'supplierContracts.currency' | translate }}</label>
          <p-select inputId="new-currency" formControlName="currencyCode" [options]="currencyOptions" optionLabel="label" optionValue="value" appendTo="body" />
          <p class="contracts__hint">{{ 'supplierContracts.currencyHint' | translate }}</p>
        </div>

        <div class="inventory-field">
          <label for="new-from">{{ 'supplierContracts.effectiveFrom' | translate }}</label>
          <p-datepicker inputId="new-from" formControlName="effectiveFrom" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" appendTo="body" />
        </div>

        <div class="inventory-field">
          <label for="new-to">{{ 'supplierContracts.effectiveTo' | translate }}</label>
          <p-datepicker inputId="new-to" formControlName="effectiveTo" [placeholder]="'common.datePlaceholder' | translate" dateFormat="yy-mm-dd" appendTo="body" />
          <p class="contracts__hint">{{ 'supplierContracts.effectiveToHint' | translate }}</p>
        </div>

        <div class="inventory-field">
          <label for="new-payment">{{ 'supplierContracts.paymentTerms' | translate }}</label>
          <input id="new-payment" pInputText formControlName="paymentTerms" />
        </div>
      </div>
    </his-inventory-form-dialog>
  `,
  styleUrl: './supplier-contract-list.page.scss',
})
export class SupplierContractListPage {
  protected readonly currencyOptions = CURRENCY_OPTIONS;

  private readonly contractService = inject(SupplierContractService);
  private readonly supplierService = inject(SupplierService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly localizedName = inject(LocalizedNamePipe);

  protected readonly permissionService = inject(PermissionService);

  protected readonly contractColumns = computed<DataTableColumn<SupplierContract>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('supplierContracts.number'), alwaysVisible: true },
      {
        key: 'supplier',
        header: this.translate.instant('common.supplier'),
        cell: (row) => this.localizedName.transform(row.supplierName, row.supplierArabicName),
      },
      { key: 'effectivePeriod', header: this.translate.instant('supplierContracts.effectivePeriod') },
      {
        key: 'scope',
        header: this.translate.instant('supplierContracts.scope'),
        cell: (row) => row.facilityWarehouseName ?? this.translate.instant('supplierContracts.allFacilities'),
      },
      { key: 'pricedItems', header: this.translate.instant('supplierContracts.pricedItems'), cell: (row) => String(row.lineCount) },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly varianceColumns = computed<DataTableColumn<PriceVarianceLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'purchaseOrder', header: this.translate.instant('supplierContracts.purchaseOrder'), alwaysVisible: true },
      { key: 'item', header: this.translate.instant('common.item') },
      { key: 'supplier', header: this.translate.instant('common.supplier'), cell: (row) => row.supplierName },
      { key: 'contract', header: this.translate.instant('supplierContracts.contract'), cell: (row) => row.contractNumber },
      {
        key: 'contractPrice',
        header: this.translate.instant('supplierContracts.contractPrice'),
        cell: (row) => this.decimalPipe.transform(row.contractPrice, '1.2-4') ?? '',
      },
      {
        key: 'orderedPrice',
        header: this.translate.instant('supplierContracts.orderedPrice'),
        cell: (row) => this.decimalPipe.transform(row.orderedPrice, '1.2-4') ?? '',
      },
      { key: 'variance', header: this.translate.instant('supplierContracts.variance') },
    ];
  });

  protected readonly contracts = signal<SupplierContract[]>([]);
  protected readonly variances = signal<PriceVarianceLine[]>([]);
  protected readonly loading = signal(false);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an empty
   * table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  protected reload(): void {
    this.load();
  }

  protected readonly loadingVariances = signal(false);
  protected readonly saving = signal(false);
  protected readonly createVisible = signal(false);
  protected readonly activeTab = signal<'contracts' | 'variances'>('contracts');

  protected readonly supplierId = signal<string | null>(null);
  protected readonly status = signal<SupplierContractStatus | null>(null);
  protected readonly activeOnly = signal(false);

  protected readonly supplierOptions = signal<{ label: string; value: string | null }[]>([]);
  protected readonly supplierChoices = signal<{ label: string; value: string }[]>([]);

  protected readonly statusOptions = signal<{ label: string; value: SupplierContractStatus | null }[]>([
    { label: this.translate.instant('supplierContracts.allStatuses'), value: null },
    { label: this.translate.instant('supplierContracts.status.Draft'), value: 'Draft' },
    { label: this.translate.instant('supplierContracts.status.Active'), value: 'Active' },
    { label: this.translate.instant('supplierContracts.status.Terminated'), value: 'Terminated' },
  ]);

  protected readonly form = this.formBuilder.nonNullable.group({
    contractNumber: ['', [Validators.required, Validators.maxLength(64)]],
    supplierId: ['', Validators.required],
    currencyCode: [DEFAULT_CURRENCY, [Validators.required, Validators.minLength(3), Validators.maxLength(3)]],
    effectiveFrom: [new Date(), Validators.required],
    effectiveTo: [null as Date | null],
    paymentTerms: [''],
  });

  constructor() {
    this.supplierService.list().subscribe((suppliers: Supplier[]) => {
      this.supplierOptions.set([
        { label: this.translate.instant('supplierContracts.allSuppliers'), value: null },
        ...suppliers.map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })),
      ]);

      this.supplierChoices.set(suppliers.map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })));
    });

    this.load();
  }

  protected statusSeverity(status: SupplierContractStatus): TagSeverity {
    return STATUS_SEVERITY[status] ?? 'secondary';
  }

  protected onTabChange(value: unknown): void {
    const tab = value as 'contracts' | 'variances';
    this.activeTab.set(tab);

    if (tab === 'variances' && this.variances().length === 0) {
      this.loadVariances();
    }
  }

  protected onSupplierChange(supplierId: string | null): void {
    this.supplierId.set(supplierId);
    this.load();
  }

  protected onStatusChange(status: SupplierContractStatus | null): void {
    this.status.set(status);
    this.load();
  }

  protected onActiveOnlyChange(activeOnly: boolean): void {
    this.activeOnly.set(activeOnly);
    this.load();
  }

  protected open(contract: SupplierContract): void {
    void this.router.navigate(['/supplier-contracts', contract.id]);
  }

  protected openCreate(): void {
    this.form.reset({
      contractNumber: '',
      supplierId: '',
      currencyCode: DEFAULT_CURRENCY,
      effectiveFrom: new Date(),
      effectiveTo: null,
      paymentTerms: '',
    });

    this.createVisible.set(true);
  }

  protected submit(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    this.contractService
      .create(
        {
          contractNumber: value.contractNumber,
          supplierId: value.supplierId,
          currencyCode: value.currencyCode.toUpperCase(),
          effectiveFrom: toDateOnly(value.effectiveFrom),
          effectiveTo: value.effectiveTo ? toDateOnly(value.effectiveTo) : null,
          paymentTerms: value.paymentTerms || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('supplierContracts.created'));
          this.saving.set(false);
          this.createVisible.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('supplierContracts.createError'));
          this.saving.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.contractService
      .list({ supplierId: this.supplierId(), status: this.status(), activeOnly: this.activeOnly() })
      .subscribe({
        next: (contracts) => {
          this.contracts.set(contracts);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('supplierContracts.loadError'));
          this.loading.set(false);
        },
      });
  }

  private loadVariances(): void {
    this.loadingVariances.set(true);

    this.contractService.listPriceVariances(null).subscribe({
      next: (variances) => {
        this.variances.set(variances);
        this.loadingVariances.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('supplierContracts.loadError'));
        this.loadingVariances.set(false);
      },
    });
  }
}

/** The API takes a plain date; sending an ISO instant would shift the day across time zones. */
function toDateOnly(date: Date): string {
  const month = `${date.getMonth() + 1}`.padStart(2, '0');
  const day = `${date.getDate()}`.padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}
