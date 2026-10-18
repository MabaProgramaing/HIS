import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormBuilder, FormsModule, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { PickerOption } from '../shared/invoice-lines-editor.component';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { TaxCode } from '../tax/tax.models';
import { TaxService } from '../tax/tax.service';
import {
  LandedCostAllocation,
  LandedCostAllocationBasis,
  LandedCostAllocationStatus,
  LandedCostAllocationSummary,
  LandedCostChargeType,
  LandedCostDraftRequest,
  LandedCostPayee,
  LandedCostReceiptCandidate,
  LandedCostTreatment,
} from './landed-cost.models';
import { Company, CompanyService } from '../shared/company.service';
import { LandedCostService } from './landed-cost.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return localDateKey();
}

/** gl-input type="number" hands back the raw text; an empty box means "not stated", not zero. */
function toNumber(value: unknown): number | null {
  return value === null || value === undefined || value === '' ? null : Number(value);
}

function thirdPartyNamesSupplier(group: AbstractControl): ValidationErrors | null {
  const { payee, supplierId } = group.value as { payee: LandedCostPayee; supplierId: string | null };
  return payee === 'ThirdParty' && !supplierId ? { supplierRequired: true } : null;
}

function createLineForm(formBuilder: FormBuilder, goodsReceiptLineId: string) {
  return formBuilder.nonNullable.group({
    goodsReceiptLineId: [goodsReceiptLineId, Validators.required],
    weightKg: [null as number | null, Validators.min(0)],
    volumeCubicMetres: [null as number | null, Validators.min(0)],
    customFactor: [null as number | null, Validators.min(0)],
  });
}

function createChargeForm(formBuilder: FormBuilder) {
  return formBuilder.nonNullable.group(
    {
      chargeType: ['Shipping' as LandedCostChargeType, Validators.required],
      treatment: ['InventoryCost' as LandedCostTreatment, Validators.required],
      allocationBasis: ['Value' as LandedCostAllocationBasis, Validators.required],
      payee: ['GoodsSupplier' as LandedCostPayee, Validators.required],
      supplierId: [null as string | null],
      reference: ['', Validators.maxLength(64)],
      amount: [null as number | null, [Validators.required, Validators.min(0.0001)]],
      taxCodeId: [null as string | null],
      isTaxRecoverable: [true],
      expenseAccountId: [null as string | null],
    },
    { validators: thirdPartyNamesSupplier },
  );
}

// Each option's label is the catalog key `landedCosts.<group>.<id>`.
const CHARGE_TYPES: LandedCostChargeType[] = ['Shipping', 'Customs', 'Insurance', 'HandlingFee', 'ServiceFee'];
const TREATMENTS: LandedCostTreatment[] = ['InventoryCost', 'Expense'];
const BASES: LandedCostAllocationBasis[] = ['Quantity', 'Weight', 'Value', 'Volume', 'Custom'];
const PAYEES: LandedCostPayee[] = ['GoodsSupplier', 'ThirdParty'];
const STATUSES: LandedCostAllocationStatus[] = ['Draft', 'Posted', 'Cancelled', 'Reversed'];

interface LineInfo {
  receiptNumber: string;
  itemLabel: string;
  quantity: number;
  unitCost: number;
  landedCostPerUnit: number;
}

/**
 * Landed cost (spec §131-132): pick the goods receipts a shipment arrived on, record its charges -- each
 * classified as inventory cost or expense, billed by the goods supplier or a third party, and shared by
 * quantity, weight, value, volume or a custom factor -- preview what each received line ends up costing,
 * then save a draft for someone with posting rights to capitalise and journal.
 */
@Component({
  selector: 'his-billing-landed-cost-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    NgTemplateOutlet,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DialogModule,
    InputTextModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>{{ 'landedCosts.title' | translate }}</h1>
            <p class="inv-page__subtitle">{{ 'landedCosts.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'landedCosts.newLandedCost' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'landedCosts.newLandedCost' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
            <div class="inv-page__row">
              <gl-input [label]="'landedCosts.allocationDate' | translate" type="date" [required]="true" formControlName="allocationDate" />
              <gl-input [label]="'common.description' | translate" formControlName="description" />
              @if (activeCompanies().length > 0) {
                <gl-select [label]="'landedCosts.company' | translate" formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'landedCosts.noCompany' | translate" />
              }
            </div>

            <div class="inv-page__row">
              <gl-select [label]="'landedCosts.goodsReceipt' | translate" [options]="receiptOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'landedCosts.searchReceipts' | translate" [ngModel]="receiptId()" (ngModelChange)="receiptId.set($event)" [ngModelOptions]="{ standalone: true }" />
              <div class="inv-page__form-actions">
                <p-button type="button" severity="secondary" [label]="'landedCosts.addReceiptLines' | translate" [disabled]="!receiptId()" (onClick)="addReceipt()" />
              </div>
            </div>

            @if (form.controls.receiptLines.length > 0) {
              <table class="inv-page__lines" formArrayName="receiptLines">
                <thead>
                  <tr>
                    <th>{{ 'landedCosts.col.receipt' | translate }}</th><th>{{ 'landedCosts.col.item' | translate }}</th><th>{{ 'landedCosts.col.qty' | translate }}</th><th>{{ 'landedCosts.col.unitCost' | translate }}</th><th>{{ 'landedCosts.col.landedSoFar' | translate }}</th>
                    <th>{{ 'landedCosts.col.weightKg' | translate }}</th><th>{{ 'landedCosts.col.volume' | translate }}</th><th>{{ 'landedCosts.col.customFactor' | translate }}</th><th><span class="inv-page__sr-only">{{ 'common.remove' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of form.controls.receiptLines.controls; track line.controls.goodsReceiptLineId.value; let i = $index) {
                    @let info = lineInfo()[line.controls.goodsReceiptLineId.value];
                    <tr [formGroupName]="i">
                      <td>{{ info?.receiptNumber }}</td>
                      <td>{{ info?.itemLabel }}</td>
                      <td>{{ info?.quantity | number: '1.0-4' }}</td>
                      <td>{{ info?.unitCost | number: '1.2-4' }}</td>
                      <td>{{ info?.landedCostPerUnit | number: '1.2-4' }}</td>
                      <td><input pInputText type="number" min="0" step="any" formControlName="weightKg" [attr.aria-label]="'landedCosts.aria.weightOf' | translate: { item: info?.itemLabel }" /></td>
                      <td><input pInputText type="number" min="0" step="any" formControlName="volumeCubicMetres" [attr.aria-label]="'landedCosts.aria.volumeOf' | translate: { item: info?.itemLabel }" /></td>
                      <td><input pInputText type="number" min="0" step="any" formControlName="customFactor" [attr.aria-label]="'landedCosts.aria.customFactorOf' | translate: { item: info?.itemLabel }" /></td>
                      <td><p-button type="button" icon="pi pi-times" [text]="true" severity="danger" [ariaLabel]="'landedCosts.aria.remove' | translate: { item: info?.itemLabel }" (onClick)="form.controls.receiptLines.removeAt(i)" /></td>
                    </tr>
                  }
                </tbody>
              </table>
              <p class="inv-page__subtitle">{{ 'landedCosts.linesHint' | translate }}</p>
            }

            <div formArrayName="charges" class="inv-page__form">
              @for (charge of form.controls.charges.controls; track charge; let i = $index) {
                <fieldset class="landed-cost__charge" [formGroupName]="i">
                  <legend>{{ 'landedCosts.chargeN' | translate: { n: i + 1 } }}</legend>
                  <div class="inv-page__row">
                    <gl-select [label]="'landedCosts.charge' | translate" [required]="true" formControlName="chargeType" [options]="chargeTypes()" optionLabel="label" optionValue="id" />
                    <gl-select [label]="'landedCosts.classification' | translate" [required]="true" formControlName="treatment" [options]="treatments()" optionLabel="label" optionValue="id" />
                    <gl-select [label]="'landedCosts.billedBy' | translate" [required]="true" formControlName="payee" [options]="payees()" optionLabel="label" optionValue="id" />
                  </div>
                  <div class="inv-page__row">
                    @if (charge.controls.treatment.value === 'InventoryCost') {
                      <gl-select [label]="'landedCosts.allocate' | translate" [required]="true" formControlName="allocationBasis" [options]="bases()" optionLabel="label" optionValue="id" />
                    } @else {
                      <gl-select [label]="'landedCosts.expenseAccount' | translate" formControlName="expenseAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'landedCosts.postingRuleDefault' | translate" />
                    }
                    <gl-select [label]="'common.supplier' | translate" [required]="charge.controls.payee.value === 'ThirdParty'" formControlName="supplierId" [options]="supplierOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'landedCosts.whoWillInvoice' | translate" />
                    <gl-input [label]="'landedCosts.documentNo' | translate" formControlName="reference" />
                  </div>
                  <div class="inv-page__row">
                    <gl-input [label]="'landedCosts.amountBeforeTax' | translate" type="number" [required]="true" formControlName="amount" />
                    <gl-select [label]="'landedCosts.taxCode' | translate" formControlName="taxCodeId" [options]="taxCodeOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'landedCosts.notTaxable' | translate" />
                    <label class="inv-page__field landed-cost__checkbox">
                      <p-checkbox formControlName="isTaxRecoverable" [binary]="true" [inputId]="'lc-recoverable-' + i" />
                      {{ 'landedCosts.taxRecoverable' | translate }}
                    </label>
                  </div>
                  @if (charge.hasError('supplierRequired')) {
                    <p class="landed-cost__error">{{ 'landedCosts.supplierRequired' | translate }}</p>
                  }
                  <div class="inv-page__form-actions">
                    <p-button type="button" severity="danger" [text]="true" [label]="'landedCosts.removeCharge' | translate" [disabled]="form.controls.charges.length === 1" (onClick)="form.controls.charges.removeAt(i)" />
                  </div>
                </fieldset>
              }
            </div>

            <div class="inv-page__form-actions">
              <p-button type="button" severity="secondary" [label]="'landedCosts.addCharge' | translate" icon="pi pi-plus" (onClick)="addCharge()" />
              <p-button type="button" severity="secondary" [label]="'landedCosts.previewAllocation' | translate" [loading]="previewing()" [disabled]="form.invalid" (onClick)="runPreview()" />
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="'landedCosts.saveDraft' | translate" />
            </div>
          </form>

          @if (preview(); as p) {
            <h3>{{ 'landedCosts.costImpact' | translate }}</h3>
            <ng-container *ngTemplateOutlet="impact; context: { $implicit: p }" />
          }
        </p-dialog>

        <p-card [header]="'landedCosts.title' | translate">
          <div class="inv-page__row">
            <gl-select [label]="'common.status' | translate" [options]="statuses()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'common.all' | translate" [ngModel]="statusFilter()" (ngModelChange)="onStatusFilter($event)" [ngModelOptions]="{ standalone: true }" />
          </div>

          @if (allocations().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'landedCosts.empty' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'landedCosts.emptyHint' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="allocations()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'landedCosts.col.number' | translate }}</th>
                  <th>{{ 'common.date' | translate }}</th>
                  <th>{{ 'landedCosts.col.receipts' | translate }}</th>
                  <th>{{ 'landedCosts.col.charges' | translate }}</th>
                  <th>{{ 'landedCosts.col.inventoryCost' | translate }}</th>
                  <th>{{ 'landedCosts.col.expense' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="inv-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td class="inv-page__number">{{ row.number }}</td>
                  <td>{{ row.allocationDate }}</td>
                  <td>{{ row.goodsReceiptNumbers.join(', ') }}</td>
                  <td>{{ row.chargeCount }}</td>
                  <td>{{ row.inventoryCostTotal | number: '1.2-2' }}</td>
                  <td>{{ row.expenseTotal | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="statusSeverity(row.status)" [value]="('landedCosts.status.' + row.status) | translate" /></td>
                  <td class="inv-page__actions-col">
                    <p-button severity="secondary" [text]="true" [label]="'common.view' | translate" (onClick)="view(row)" />
                    @if (row.status === 'Draft') {
                      <p-button severity="success" [text]="true" [label]="'common.post' | translate" (onClick)="post(row)" />
                      <p-button severity="danger" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancel(row)" />
                    }
                    @if (row.status === 'Posted') {
                      <p-button severity="danger" [text]="true" [label]="'landedCosts.reverse' | translate" (onClick)="reverse(row)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }

          @if (selected(); as s) {
            <h3>{{ s.number }} -- {{ ('landedCosts.status.' + s.status) | translate }}</h3>
            <table class="inv-page__lines">
              <thead>
                <tr><th>#</th><th>{{ 'landedCosts.charge' | translate }}</th><th>{{ 'landedCosts.classification' | translate }}</th><th>{{ 'landedCosts.billedBy' | translate }}</th><th>{{ 'landedCosts.col.basis' | translate }}</th><th>{{ 'common.amount' | translate }}</th><th>{{ 'landedCosts.col.tax' | translate }}</th><th>{{ 'landedCosts.col.cost' | translate }}</th></tr>
              </thead>
              <tbody>
                @for (c of s.charges; track c.id) {
                  <tr>
                    <td>{{ c.lineNumber }}</td>
                    <td>{{ label(chargeTypes(), c.chargeType) }}{{ c.reference ? ' · ' + c.reference : '' }}</td>
                    <td>{{ label(treatments(), c.treatment) }}</td>
                    <td>{{ c.supplierName ?? label(payees(), c.payee) }}</td>
                    <td>{{ c.treatment === 'InventoryCost' ? label(bases(), c.allocationBasis) : '--' }}</td>
                    <td>{{ c.amount | number: '1.2-4' }}</td>
                    <td>{{ c.taxCode ? c.taxCode + ' ' + (c.taxAmount | number: '1.2-4') + (c.isTaxRecoverable ? ('landedCosts.recoverableSuffix' | translate) : '') : '--' }}</td>
                    <td>{{ c.costAmount | number: '1.2-4' }}</td>
                  </tr>
                }
              </tbody>
            </table>
            <ng-container *ngTemplateOutlet="impact; context: { $implicit: s }" />
          }
        </p-card>
      </div>
    </gl-app-shell-layout>

    <ng-template #impact let-a>
      <table class="inv-page__lines">
        <thead>
          <tr>
            <th>{{ 'landedCosts.col.receipt' | translate }}</th><th>{{ 'landedCosts.col.item' | translate }}</th><th>{{ 'landedCosts.col.qty' | translate }}</th><th>{{ 'landedCosts.col.unitCost' | translate }}</th>
            @for (c of a.charges; track c.id) {
              @if (c.treatment === 'InventoryCost') {
                <th>#{{ c.lineNumber }} {{ label(chargeTypes(), c.chargeType) }}</th>
              }
            }
            <th>{{ 'landedCosts.col.allocated' | translate }}</th><th>{{ 'landedCosts.col.perUnit' | translate }}</th><th>{{ 'landedCosts.col.landedUnitCost' | translate }}</th>
            @if (a.status === 'Posted') {
              <th>{{ 'landedCosts.col.capitalised' | translate }}</th><th>{{ 'landedCosts.col.toConsumption' | translate }}</th>
            }
          </tr>
        </thead>
        <tbody>
          @for (line of a.lines; track line.id) {
            <tr>
              <td>{{ line.goodsReceiptNumber }}</td>
              <td>{{ line.itemCode }} -- {{ line.itemName }}</td>
              <td>{{ line.quantity | number: '1.0-4' }}</td>
              <td>{{ line.unitCost | number: '1.2-4' }}</td>
              @for (share of line.shares; track share.chargeId) {
                <td>{{ share.amount | number: '1.2-4' }}</td>
              }
              <td>{{ line.allocatedAmount | number: '1.2-4' }}</td>
              <td>{{ line.allocatedPerUnit | number: '1.2-6' }}</td>
              <td><strong>{{ line.landedUnitCost | number: '1.2-6' }}</strong></td>
              @if (a.status === 'Posted') {
                <td>{{ line.capitalizedAmount | number: '1.2-4' }}</td>
                <td>{{ line.consumedAmount | number: '1.2-4' }}</td>
              }
            </tr>
          }
        </tbody>
      </table>
      <p class="inv-page__subtitle">
        {{
          'landedCosts.totals'
            | translate
              : {
                  inventory: (a.inventoryCostTotal | number: '1.2-4'),
                  expense: (a.expenseTotal | number: '1.2-4'),
                  tax: (a.taxTotal | number: '1.2-4'),
                  journal: (a.costTotal | number: '1.2-4'),
                }
        }}
      </p>
    </ng-template>
  `,
  styleUrls: ['../sales-invoices/sales-invoice-list.page.scss', './landed-cost.page.scss'],
})
export class LandedCostPage {
  private readonly service = inject(LandedCostService);
  private readonly supplierService = inject(SupplierService);
  private readonly accountService = inject(AccountService);
  private readonly taxService = inject(TaxService);
  private readonly toastService = inject(ToastService);
  private readonly companyService = inject(CompanyService);
  protected readonly saveDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  /** `{ id, label }` options labelled from `landedCosts.<group>.<id>`; re-built on a language switch. */
  private options<T extends string>(group: string, ids: T[]) {
    return computed(() => {
      this.translate.currentLang();
      return ids.map((id) => ({ id, label: this.translate.instant(`landedCosts.${group}.${id}`) as string }));
    });
  }

  protected readonly chargeTypes = this.options('chargeType', CHARGE_TYPES);
  protected readonly treatments = this.options('treatment', TREATMENTS);
  protected readonly bases = this.options('basis', BASES);
  protected readonly payees = this.options('payee', PAYEES);
  protected readonly statuses = this.options('status', STATUSES);

  private readonly candidates = signal<LandedCostReceiptCandidate[]>([]);
  private readonly suppliers = signal<Supplier[]>([]);
  private readonly accounts = signal<Account[]>([]);
  private readonly taxCodes = signal<TaxCode[]>([]);

  protected readonly allocations = signal<LandedCostAllocationSummary[]>([]);
  protected readonly selected = signal<LandedCostAllocation | null>(null);
  protected readonly preview = signal<LandedCostAllocation | null>(null);
  protected readonly lineInfo = signal<Record<string, LineInfo>>({});
  protected readonly receiptId = signal<string | null>(null);
  protected readonly statusFilter = signal<LandedCostAllocationStatus | null>(null);
  protected readonly saving = signal(false);
  protected readonly previewing = signal(false);

  protected readonly receiptOptions = computed<PickerOption[]>(() =>
    this.candidates().map((r) => ({ id: r.id, label: `${r.number} -- ${r.purchaseOrderNumber} -- ${r.supplierName} (${r.warehouseName})` })),
  );
  protected readonly supplierOptions = computed<PickerOption[]>(() => this.suppliers().map((s) => ({ id: s.id, label: `${s.code} -- ${s.name}` })));
  protected readonly accountOptions = computed<PickerOption[]>(() =>
    this.accounts()
      .filter((a) => a.isPostingAccount && a.type === 'Expense')
      .map((a) => ({ id: a.id, label: `${a.code} -- ${a.name}` })),
  );
  protected readonly taxCodeOptions = computed<PickerOption[]>(() => this.taxCodes().map((t) => ({ id: t.id, label: `${t.code} -- ${t.name} (${t.rate}%)` })));

  protected readonly form = this.formBuilder.nonNullable.group({
    allocationDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    description: ['', Validators.maxLength(1000)],
    companyId: [null as string | null],
    receiptLines: new FormArray([] as ReturnType<typeof createLineForm>[], Validators.minLength(1)),
    charges: new FormArray([createChargeForm(this.formBuilder)], Validators.minLength(1)),
  });

  constructor() {
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.load();
    this.service.receiptCandidates().subscribe((receipts) => this.candidates.set(receipts));
    this.supplierService.list(false).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.taxService.listCodes(false).subscribe((codes) => this.taxCodes.set(codes));

    // A preview describes the form as it was; once anything changes it no longer does.
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.preview.set(null));
  }

  protected label<T extends string>(options: { id: T; label: string }[], id: T): string {
    return options.find((o) => o.id === id)?.label ?? id;
  }

  protected statusSeverity(status: LandedCostAllocationStatus): 'secondary' | 'success' | 'danger' {
    if (status === 'Posted') return 'success';
    if (status === 'Cancelled' || status === 'Reversed') return 'danger';
    return 'secondary';
  }

  protected onStatusFilter(status: LandedCostAllocationStatus | null): void {
    this.statusFilter.set(status);
    this.load();
  }

  protected addReceipt(): void {
    const receipt = this.candidates().find((r) => r.id === this.receiptId());

    if (!receipt) {
      return;
    }

    const present = new Set(this.form.controls.receiptLines.controls.map((c) => c.controls.goodsReceiptLineId.value));
    const costed = receipt.lines.filter((l) => l.unitCost !== null && !present.has(l.id));

    if (costed.length === 0) {
      this.toastService.error(this.translate.instant('landedCosts.toast.allLinesPresent', { number: receipt.number }));
      return;
    }

    this.lineInfo.update((info) => {
      const next = { ...info };
      for (const l of costed) {
        next[l.id] = {
          receiptNumber: receipt.number,
          itemLabel: `${l.itemCode} -- ${l.itemName}${l.lotNumber ? ` ${this.translate.instant('landedCosts.lotSuffix', { lot: l.lotNumber })}` : ''}`,
          quantity: l.quantity,
          unitCost: l.unitCost ?? 0,
          landedCostPerUnit: l.landedCostPerUnit,
        };
      }
      return next;
    });

    for (const l of costed) {
      this.form.controls.receiptLines.push(createLineForm(this.formBuilder, l.id));
    }

    this.receiptId.set(null);
  }

  protected addCharge(): void {
    this.form.controls.charges.push(createChargeForm(this.formBuilder));
  }

  protected runPreview(): void {
    if (this.form.invalid) {
      return;
    }

    this.previewing.set(true);

    this.service.preview(this.toRequest()).subscribe({
      next: (result) => {
        this.preview.set(result);
        this.previewing.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('landedCosts.toast.previewFailed'));
        this.previewing.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    this.saving.set(true);

    this.service.create(this.toRequest(), crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('landedCosts.toast.saved'));
        this.form.controls.receiptLines.clear();
        this.form.controls.charges.clear();
        this.form.controls.charges.push(createChargeForm(this.formBuilder));
        this.form.reset({ allocationDate: today(), description: '' });
        this.lineInfo.set({});
        this.saving.set(false);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('landedCosts.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }

  protected view(row: LandedCostAllocationSummary): void {
    this.service.get(row.id).subscribe({
      next: (allocation) => this.selected.set(allocation),
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('landedCosts.toast.loadFailed')),
    });
  }

  protected async post(row: LandedCostAllocationSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('landedCosts.confirmPost.title'),
      message: this.translate.instant('landedCosts.confirmPost.message', { number: row.number }),
      confirmLabel: this.translate.instant('common.post'),
    });

    if (!confirmed) {
      return;
    }

    this.service.post(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('landedCosts.toast.posted', { number: row.number }));
        this.load();
        this.view(row);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('landedCosts.toast.postFailed')),
    });
  }

  protected async cancel(row: LandedCostAllocationSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('landedCosts.confirmCancel.title'),
      message: this.translate.instant('landedCosts.confirmCancel.message', { number: row.number }),
      confirmLabel: this.translate.instant('landedCosts.confirmCancel.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.cancel(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('landedCosts.toast.cancelled', { number: row.number }));
        if (this.selected()?.id === row.id) {
          this.selected.set(null);
        }
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('landedCosts.toast.cancelFailed')),
    });
  }

  /** Undoes a posted landed cost: the batches go back to the supplier's cost and the accruals are released. */
  protected async reverse(row: LandedCostAllocationSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('landedCosts.confirmReverse.title'),
      message: this.translate.instant('landedCosts.confirmReverse.message', { number: row.number }),
      confirmLabel: this.translate.instant('landedCosts.reverse'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.reverse(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('landedCosts.toast.reversed', { number: row.number }));
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('landedCosts.toast.reverseFailed')),
    });
  }

  private toRequest(): LandedCostDraftRequest {
    const value = this.form.getRawValue();

    return {
      allocationDate: value.allocationDate,
      description: value.description || null,
      companyId: value.companyId,
      receiptLines: value.receiptLines.map((l) => ({
        goodsReceiptLineId: l.goodsReceiptLineId,
        weightKg: toNumber(l.weightKg),
        volumeCubicMetres: toNumber(l.volumeCubicMetres),
        customFactor: toNumber(l.customFactor),
      })),
      charges: value.charges.map((c) => ({
        chargeType: c.chargeType,
        treatment: c.treatment,
        allocationBasis: c.allocationBasis,
        payee: c.payee,
        amount: toNumber(c.amount) ?? 0,
        supplierId: c.supplierId,
        reference: c.reference || null,
        taxCodeId: c.taxCodeId,
        isTaxRecoverable: c.isTaxRecoverable,
        expenseAccountId: c.treatment === 'Expense' ? c.expenseAccountId : null,
      })),
    };
  }

  private load(): void {
    this.service.list(this.statusFilter()).subscribe((allocations) => this.allocations.set(allocations));
  }
}
