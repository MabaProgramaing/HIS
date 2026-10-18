import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormBuilder, FormsModule, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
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
  return new Date().toISOString().slice(0, 10);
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

const CHARGE_TYPES: { id: LandedCostChargeType; label: string }[] = [
  { id: 'Shipping', label: 'Shipping / Freight' },
  { id: 'Customs', label: 'Customs Duty' },
  { id: 'Insurance', label: 'Insurance' },
  { id: 'HandlingFee', label: 'Handling Fee' },
  { id: 'ServiceFee', label: 'Service Fee' },
];

const TREATMENTS: { id: LandedCostTreatment; label: string }[] = [
  { id: 'InventoryCost', label: 'Inventory Cost (capitalise)' },
  { id: 'Expense', label: 'Expense' },
];

const BASES: { id: LandedCostAllocationBasis; label: string }[] = [
  { id: 'Quantity', label: 'By Quantity' },
  { id: 'Weight', label: 'By Weight (kg)' },
  { id: 'Value', label: 'By Value' },
  { id: 'Volume', label: 'By Volume (m³)' },
  { id: 'Custom', label: 'By Custom Factor' },
];

const PAYEES: { id: LandedCostPayee; label: string }[] = [
  { id: 'GoodsSupplier', label: 'Goods Supplier (on their invoice)' },
  { id: 'ThirdParty', label: 'Third Party (forwarder, broker, insurer)' },
];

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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>Landed Costs</h1>
            <p class="inv-page__subtitle">Freight, customs, insurance and handling are part of what goods cost. Inventory-cost charges are shared across the received lines and raise their unit cost -- and so what they cost when issued; expense charges go straight to an expense account.</p>
          </div>
          <p-button label="New Landed Cost" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-dialog header="New Landed Cost" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
            <div class="inv-page__row">
              <gl-input label="Allocation Date" type="date" [required]="true" formControlName="allocationDate" />
              <gl-input label="Description" formControlName="description" />
              @if (activeCompanies().length > 0) {
                <gl-select label="Company" formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="(no company)" />
              }
            </div>

            <div class="inv-page__row">
              <gl-select label="Goods Receipt" [options]="receiptOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Search receipts..." [ngModel]="receiptId()" (ngModelChange)="receiptId.set($event)" [ngModelOptions]="{ standalone: true }" />
              <div class="inv-page__form-actions">
                <p-button type="button" severity="secondary" label="Add Receipt Lines" [disabled]="!receiptId()" (onClick)="addReceipt()" />
              </div>
            </div>

            @if (form.controls.receiptLines.length > 0) {
              <table class="inv-page__lines" formArrayName="receiptLines">
                <thead>
                  <tr>
                    <th>Receipt</th><th>Item</th><th>Qty</th><th>Unit Cost</th><th>Landed so far</th>
                    <th>Weight (kg)</th><th>Volume (m³)</th><th>Custom Factor</th><th><span class="inv-page__sr-only">Remove</span></th>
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
                      <td><input pInputText type="number" min="0" step="any" formControlName="weightKg" [attr.aria-label]="'Weight of ' + info?.itemLabel" /></td>
                      <td><input pInputText type="number" min="0" step="any" formControlName="volumeCubicMetres" [attr.aria-label]="'Volume of ' + info?.itemLabel" /></td>
                      <td><input pInputText type="number" min="0" step="any" formControlName="customFactor" [attr.aria-label]="'Custom factor of ' + info?.itemLabel" /></td>
                      <td><p-button type="button" icon="pi pi-times" [text]="true" severity="danger" [ariaLabel]="'Remove ' + info?.itemLabel" (onClick)="form.controls.receiptLines.removeAt(i)" /></td>
                    </tr>
                  }
                </tbody>
              </table>
              <p class="inv-page__subtitle">Weight, volume and custom factor are only needed on lines when a charge is shared on that basis -- use the shipped figures from the bill of lading.</p>
            }

            <div formArrayName="charges" class="inv-page__form">
              @for (charge of form.controls.charges.controls; track charge; let i = $index) {
                <fieldset class="landed-cost__charge" [formGroupName]="i">
                  <legend>Charge {{ i + 1 }}</legend>
                  <div class="inv-page__row">
                    <gl-select label="Charge" [required]="true" formControlName="chargeType" [options]="chargeTypes" optionLabel="label" optionValue="id" />
                    <gl-select label="Classification" [required]="true" formControlName="treatment" [options]="treatments" optionLabel="label" optionValue="id" />
                    <gl-select label="Billed By" [required]="true" formControlName="payee" [options]="payees" optionLabel="label" optionValue="id" />
                  </div>
                  <div class="inv-page__row">
                    @if (charge.controls.treatment.value === 'InventoryCost') {
                      <gl-select label="Allocate" [required]="true" formControlName="allocationBasis" [options]="bases" optionLabel="label" optionValue="id" />
                    } @else {
                      <gl-select label="Expense Account" formControlName="expenseAccountId" [options]="accountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Posting rule default" />
                    }
                    <gl-select label="Supplier" [required]="charge.controls.payee.value === 'ThirdParty'" formControlName="supplierId" [options]="supplierOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Who will invoice it" />
                    <gl-input label="Document No. (bill of lading, declaration, policy)" formControlName="reference" />
                  </div>
                  <div class="inv-page__row">
                    <gl-input label="Amount (before tax)" type="number" [required]="true" formControlName="amount" />
                    <gl-select label="Tax Code" formControlName="taxCodeId" [options]="taxCodeOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Not taxable" />
                    <label class="inv-page__field landed-cost__checkbox">
                      <p-checkbox formControlName="isTaxRecoverable" [binary]="true" [inputId]="'lc-recoverable-' + i" />
                      Tax is recoverable (reclaimed as input tax, not a cost)
                    </label>
                  </div>
                  @if (charge.hasError('supplierRequired')) {
                    <p class="landed-cost__error">A charge billed by a third party must name that supplier.</p>
                  }
                  <div class="inv-page__form-actions">
                    <p-button type="button" severity="danger" [text]="true" label="Remove Charge" [disabled]="form.controls.charges.length === 1" (onClick)="form.controls.charges.removeAt(i)" />
                  </div>
                </fieldset>
              }
            </div>

            <div class="inv-page__form-actions">
              <p-button type="button" severity="secondary" label="Add Charge" icon="pi pi-plus" (onClick)="addCharge()" />
              <p-button type="button" severity="secondary" label="Preview Allocation" [loading]="previewing()" [disabled]="form.invalid" (onClick)="runPreview()" />
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" label="Save Draft" />
            </div>
          </form>

          @if (preview(); as p) {
            <h3>Cost impact per received line</h3>
            <ng-container *ngTemplateOutlet="impact; context: { $implicit: p }" />
          }
        </p-dialog>

        <p-card header="Landed Costs">
          <div class="inv-page__row">
            <gl-select label="Status" [options]="statuses" optionLabel="label" optionValue="id" [showClear]="true" placeholder="All" [ngModel]="statusFilter()" (ngModelChange)="onStatusFilter($event)" [ngModelOptions]="{ standalone: true }" />
          </div>

          @if (allocations().length === 0) {
            <div class="inv-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No landed costs yet</p>
              <p class="billing-empty__subtitle">Record a shipment's charges above against the goods receipts it arrived on.</p>
            </div>
          } @else {
            <p-table [value]="allocations()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Date</th>
                  <th>Receipts</th>
                  <th>Charges</th>
                  <th>Inventory Cost</th>
                  <th>Expense</th>
                  <th>Status</th>
                  <th class="inv-page__actions-col">Actions</th>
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
                  <td><p-tag [severity]="statusSeverity(row.status)" [value]="row.status" /></td>
                  <td class="inv-page__actions-col">
                    <p-button severity="secondary" [text]="true" label="View" (onClick)="view(row)" />
                    @if (row.status === 'Draft') {
                      <p-button severity="success" [text]="true" label="Post" (onClick)="post(row)" />
                      <p-button severity="danger" [text]="true" label="Cancel" (onClick)="cancel(row)" />
                    }
                    @if (row.status === 'Posted') {
                      <p-button severity="danger" [text]="true" label="Reverse" (onClick)="reverse(row)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }

          @if (selected(); as s) {
            <h3>{{ s.number }} -- {{ s.status }}</h3>
            <table class="inv-page__lines">
              <thead>
                <tr><th>#</th><th>Charge</th><th>Classification</th><th>Billed By</th><th>Basis</th><th>Amount</th><th>Tax</th><th>Cost</th></tr>
              </thead>
              <tbody>
                @for (c of s.charges; track c.id) {
                  <tr>
                    <td>{{ c.lineNumber }}</td>
                    <td>{{ label(chargeTypes, c.chargeType) }}{{ c.reference ? ' · ' + c.reference : '' }}</td>
                    <td>{{ label(treatments, c.treatment) }}</td>
                    <td>{{ c.supplierName ?? label(payees, c.payee) }}</td>
                    <td>{{ c.treatment === 'InventoryCost' ? label(bases, c.allocationBasis) : '--' }}</td>
                    <td>{{ c.amount | number: '1.2-4' }}</td>
                    <td>{{ c.taxCode ? c.taxCode + ' ' + (c.taxAmount | number: '1.2-4') + (c.isTaxRecoverable ? ' (recoverable)' : '') : '--' }}</td>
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
            <th>Receipt</th><th>Item</th><th>Qty</th><th>Unit Cost</th>
            @for (c of a.charges; track c.id) {
              @if (c.treatment === 'InventoryCost') {
                <th>#{{ c.lineNumber }} {{ label(chargeTypes, c.chargeType) }}</th>
              }
            }
            <th>Allocated</th><th>Per Unit</th><th>Landed Unit Cost</th>
            @if (a.status === 'Posted') {
              <th>Capitalised</th><th>To Consumption</th>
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
        Inventory cost {{ a.inventoryCostTotal | number: '1.2-4' }} · Expense {{ a.expenseTotal | number: '1.2-4' }} · Tax {{ a.taxTotal | number: '1.2-4' }} · Journal total {{ a.costTotal | number: '1.2-4' }}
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

  protected readonly chargeTypes = CHARGE_TYPES;
  protected readonly treatments = TREATMENTS;
  protected readonly bases = BASES;
  protected readonly payees = PAYEES;
  protected readonly statuses: { id: LandedCostAllocationStatus; label: string }[] = [
    { id: 'Draft', label: 'Draft' },
    { id: 'Posted', label: 'Posted' },
    { id: 'Cancelled', label: 'Cancelled' },
    { id: 'Reversed', label: 'Reversed' },
  ];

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
      this.toastService.error(`Every priced line of ${receipt.number} is already on this landed cost.`);
      return;
    }

    this.lineInfo.update((info) => {
      const next = { ...info };
      for (const l of costed) {
        next[l.id] = {
          receiptNumber: receipt.number,
          itemLabel: `${l.itemCode} -- ${l.itemName}${l.lotNumber ? ` (lot ${l.lotNumber})` : ''}`,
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
        this.toastService.error(err?.error?.detail ?? 'Failed to preview the allocation.');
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
        this.toastService.success('Landed cost saved as a draft. Post it to capitalise it into stock.');
        this.form.controls.receiptLines.clear();
        this.form.controls.charges.clear();
        this.form.controls.charges.push(createChargeForm(this.formBuilder));
        this.form.reset({ allocationDate: today(), description: '' });
        this.lineInfo.set({});
        this.saving.set(false);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'Failed to save the landed cost.');
        this.saving.set(false);
      },
    });
  }

  protected view(row: LandedCostAllocationSummary): void {
    this.service.get(row.id).subscribe({
      next: (allocation) => this.selected.set(allocation),
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to load the landed cost.'),
    });
  }

  protected async post(row: LandedCostAllocationSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Post landed cost',
      message: `Post ${row.number}? Its inventory-cost charges are added to the received lines' cost and everything is journalled. This cannot be undone, and the goods receipts can no longer be voided.`,
      confirmLabel: 'Post',
    });

    if (!confirmed) {
      return;
    }

    this.service.post(row.id).subscribe({
      next: () => {
        this.toastService.success(`${row.number} posted.`);
        this.load();
        this.view(row);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to post the landed cost.'),
    });
  }

  protected async cancel(row: LandedCostAllocationSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Cancel landed cost',
      message: `Cancel draft ${row.number}?`,
      confirmLabel: 'Cancel Draft',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.cancel(row.id).subscribe({
      next: () => {
        this.toastService.success(`${row.number} cancelled.`);
        if (this.selected()?.id === row.id) {
          this.selected.set(null);
        }
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to cancel the landed cost.'),
    });
  }

  /** Undoes a posted landed cost: the batches go back to the supplier's cost and the accruals are released. */
  protected async reverse(row: LandedCostAllocationSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Reverse landed cost',
      message: `Reverse ${row.number}? Its charges come back out of the batches' cost (and out of consumption for goods already issued), and the accruals it raised are released.`,
      confirmLabel: 'Reverse',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.service.reverse(row.id).subscribe({
      next: () => {
        this.toastService.success(`${row.number} reversed.`);
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to reverse the landed cost.'),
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
