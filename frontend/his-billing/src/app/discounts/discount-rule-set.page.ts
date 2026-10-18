import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, FormsModule, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AppShellLayoutComponent, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Customer, CustomerGroup } from '../customers/customer.models';
import { CustomerService } from '../customers/customer.service';
import { ItemLookupService } from '../price-lists/item-lookup.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { PickerOption } from '../shared/invoice-lines-editor.component';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import {
  CodeLookup,
  DiscountApplication,
  DiscountCalculationPolicy,
  DiscountDirection,
  DiscountKind,
  DiscountRule,
  DiscountRuleSet,
  DiscountStage,
  DiscountTaxBase,
  InvoiceDiscountType,
} from './discount.models';
import { DiscountService } from './discount.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

function distinctStages(group: AbstractControl): ValidationErrors | null {
  const { firstStage, secondStage, thirdStage } = group.value as Record<string, DiscountStage>;
  return new Set([firstStage, secondStage, thirdStage]).size === 3 ? null : { duplicateStage: true };
}

function createPolicyForm(formBuilder: FormBuilder) {
  return formBuilder.nonNullable.group(
    {
      firstStage: ['Line' as DiscountStage, Validators.required],
      secondStage: ['Item' as DiscountStage, Validators.required],
      thirdStage: ['Invoice' as DiscountStage, Validators.required],
      taxBase: ['AfterDiscount' as DiscountTaxBase, Validators.required],
    },
    { validators: distinctStages },
  );
}

type PolicyForm = ReturnType<typeof createPolicyForm>;

const KIND_HINTS: Record<DiscountKind, string> = {
  Customer: 'Names one customer.',
  CustomerGroup: 'Names one customer group.',
  Supplier: 'A purchase discount naming one supplier.',
  Item: 'Every rule names an item or item category.',
  Quantity: 'Line or item rules with a minimum quantity -- add one rule per tier.',
  Volume: 'Invoice rules with a minimum invoice amount -- add one rule per tier.',
  Wholesale: 'A sales discount, usually scoped to a wholesale customer group.',
  Seasonal: 'Must have an end date.',
  Promotion: 'Must have an end date.',
  Coupon: 'Applies only when picked on an invoice, never automatically.',
  Contract: 'Names the contract whose invoices it discounts.',
};

/**
 * Admin page for the Discount Engine (spec §42-43): the calculation order per direction, discount rule
 * sets (named, bilingual, scoped discount programs) and their ordered rules. A set is never edited or
 * deleted -- retire it and create a new one, so invoices priced under it stay explainable.
 */
@Component({
  selector: 'his-billing-discount-rule-set-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    InputComponent,
    SelectComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="disc-page">
        <header class="disc-page__header">
          <div>
            <h1>Discounts</h1>
            <p class="disc-page__subtitle">
              Discount programs applied to sales and purchase invoices. On each invoice line the engine takes at most one Line, one Item and one
              Invoice discount, in the calculation order below, each from what the earlier stages left; tax is then charged on the result (or on the
              gross, where tax is charged before discount). Where several rules could apply at one stage, a discount picked on the invoice beats an
              automatic one, then the most specific rule wins (item, category, contract, customer/supplier, customer group), then the highest tier
              reached, then the larger discount.
            </p>
          </div>
          <p-button label="New Discount Rule Set" icon="pi pi-plus" (onClick)="createRuleSetDialogOpen.set(true)" />
          <p-button label="Add Rule" icon="pi pi-plus" (onClick)="addRuleDialogOpen.set(true)" />
        </header>

        <p-card header="Calculation Order">
          @for (direction of directions; track direction.id) {
            <div class="disc-page__policy" [formGroup]="policyForms[direction.id]">
              <span class="disc-page__policy-name">{{ direction.label }}</span>
              <gl-select label="First" formControlName="firstStage" [options]="stages" optionLabel="label" optionValue="id" />
              <gl-select label="Second" formControlName="secondStage" [options]="stages" optionLabel="label" optionValue="id" />
              <gl-select label="Third" formControlName="thirdStage" [options]="stages" optionLabel="label" optionValue="id" />
              <gl-select label="Tax" formControlName="taxBase" [options]="taxBases" optionLabel="label" optionValue="id" />
              <p-button
                [label]="policyConfigured()[direction.id] ? 'Save' : 'Save (using default)'"
                severity="secondary"
                [disabled]="policyForms[direction.id].invalid"
                (onClick)="savePolicy(direction.id)"
              />
            </div>
          }
        </p-card>

        <p-dialog header="New Discount Rule Set" [modal]="true" [(visible)]="createRuleSetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="ruleSetForm" (ngSubmit)="createRuleSet()" class="disc-page__form">
            <div class="disc-page__row">
              <gl-input label="Code" [required]="true" formControlName="code" />
              <gl-input label="Name (English)" [required]="true" formControlName="nameEn" />
              <gl-input label="Name (Arabic)" formControlName="nameAr" />
              <gl-select label="Kind" [required]="true" formControlName="kind" [options]="kinds" optionLabel="label" optionValue="id" />
            </div>
            <p class="disc-page__muted">{{ kindHint() }}</p>
            <div class="disc-page__row">
              <gl-select label="Direction" [required]="true" formControlName="direction" [options]="directions" optionLabel="label" optionValue="id" />
              <gl-select label="Applies" [required]="true" formControlName="application" [options]="applications" optionLabel="label" optionValue="id" />
              <gl-input label="Effective From" type="date" [required]="true" formControlName="effectiveFrom" />
              <gl-input label="Effective To" type="date" formControlName="effectiveTo" />
            </div>
            <div class="disc-page__row">
              @if (ruleSetDirection() === 'Sales') {
                <gl-select label="Customer" formControlName="customerId" [options]="customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Any customer" />
                <gl-select label="Customer Group" formControlName="customerGroupId" [options]="groupOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Any group" />
              } @else {
                <gl-select label="Supplier" formControlName="supplierId" [options]="supplierOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Any supplier" />
              }
              <gl-select label="Contract" formControlName="contractId" [options]="contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Any contract" />
            </div>
            <div class="disc-page__form-actions">
              <p-button type="submit" [loading]="creatingSet()" [disabled]="ruleSetForm.invalid" label="Create Rule Set" />
            </div>
          </form>
        </p-dialog>

        <p-dialog header="Add Rule" [modal]="true" [(visible)]="addRuleDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="disc-page__subtitle">Appends a rule to a set. A tiered discount is several rules in one set with rising minimums.</p>
          <form [formGroup]="ruleForm" (ngSubmit)="addRule()" class="disc-page__form">
            <div class="disc-page__row">
              <gl-select label="Rule Set" [required]="true" formControlName="ruleSetId" [options]="activeSetOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select rule set..." />
              <gl-select label="Stage" [required]="true" formControlName="stage" [options]="stages" optionLabel="label" optionValue="id" />
              <gl-select label="Value Type" [required]="true" formControlName="valueType" [options]="valueTypes" optionLabel="label" optionValue="id" />
              <gl-input [label]="ruleValueType() === 'Percentage' ? 'Discount %' : 'Discount Amount'" type="number" [required]="true" formControlName="value" />
            </div>
            <div class="disc-page__row">
              @if (ruleStage() === 'Invoice') {
                <gl-input label="Minimum Invoice Amount" type="number" formControlName="minimumAmount" />
              } @else {
                <gl-select label="Item" formControlName="itemId" [options]="itemOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Any item" />
                <gl-select label="Item Category" formControlName="itemCategoryId" [options]="categoryOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Any category" />
                <gl-input label="Minimum Quantity" type="number" formControlName="minimumQuantity" />
              }
            </div>
            <div class="disc-page__form-actions">
              <p-button type="submit" [loading]="addingRule()" [disabled]="ruleForm.invalid" label="Add Rule" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-card>
          <ng-template #header>
            <div class="disc-page__card-header">
              <span class="disc-page__card-title">Discount Rule Sets</span>
              <label class="disc-page__toggle" for="disc-show-inactive">
                <p-checkbox inputId="disc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                Show inactive
              </label>
            </div>
          </ng-template>

          @if (ruleSets().length === 0) {
            <div class="disc-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No discount rule sets yet</p>
              <p class="billing-empty__subtitle">Create one above, then add its rules.</p>
            </div>
          } @else {
            <p-table [value]="ruleSets()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Kind</th>
                  <th>Applies</th>
                  <th>Effective</th>
                  <th>Scope</th>
                  <th>Rules</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-set>
                <tr>
                  <td class="disc-page__code">{{ set.code }}</td>
                  <td>
                    {{ set.nameEn }}
                    @if (set.nameAr) {
                      <span class="disc-page__muted" dir="rtl" lang="ar">{{ set.nameAr }}</span>
                    }
                  </td>
                  <td>{{ set.kind }}<span class="disc-page__muted">{{ set.direction }}</span></td>
                  <td>{{ set.application === 'Automatic' ? 'Automatically' : 'When picked' }}</td>
                  <td>{{ set.effectiveFrom }} &ndash; {{ set.effectiveTo || 'open' }}</td>
                  <td>{{ scopeLabel(set) }}</td>
                  <td>
                    <div class="disc-page__rules">
                      @for (rule of set.rules; track rule.id) {
                        <p-tag severity="secondary" [value]="ruleLabel(rule)" />
                      } @empty {
                        <span class="disc-page__muted">No rules yet</span>
                      }
                    </div>
                  </td>
                  <td><p-tag [severity]="set.isActive ? 'success' : 'secondary'" [value]="set.isActive ? 'Active' : 'Inactive'" /></td>
                  <td>
                    <p-button severity="secondary" [text]="true" [label]="set.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleActive(set)" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './discount-rule-set.page.scss',
})
export class DiscountRuleSetPage {
  private readonly discountService = inject(DiscountService);
  private readonly customerService = inject(CustomerService);
  private readonly supplierService = inject(SupplierService);
  private readonly itemLookupService = inject(ItemLookupService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly createRuleSetDialogOpen = signal(false);
  protected readonly addRuleDialogOpen = signal(false);
  protected readonly directions: { id: DiscountDirection; label: string }[] = [
    { id: 'Sales', label: 'Sales' },
    { id: 'Purchase', label: 'Purchases' },
  ];
  protected readonly stages: { id: DiscountStage; label: string }[] = [
    { id: 'Line', label: 'Line discount' },
    { id: 'Item', label: 'Item discount' },
    { id: 'Invoice', label: 'Invoice discount' },
  ];
  protected readonly taxBases: { id: DiscountTaxBase; label: string }[] = [
    { id: 'AfterDiscount', label: 'Tax after discount' },
    { id: 'BeforeDiscount', label: 'Tax before discount' },
  ];
  protected readonly applications: { id: DiscountApplication; label: string }[] = [
    { id: 'Automatic', label: 'Automatically' },
    { id: 'OnRequest', label: 'Only when picked' },
  ];
  protected readonly valueTypes: { id: InvoiceDiscountType; label: string }[] = [
    { id: 'Percentage', label: 'Percentage' },
    { id: 'FixedAmount', label: 'Fixed amount' },
  ];
  protected readonly kinds = (Object.keys(KIND_HINTS) as DiscountKind[]).map((id) => ({ id, label: id.replace(/([a-z])([A-Z])/g, '$1 $2') }));

  protected readonly ruleSets = signal<DiscountRuleSet[]>([]);
  protected readonly showInactive = signal(false);
  protected readonly creatingSet = signal(false);
  protected readonly addingRule = signal(false);
  protected readonly policyConfigured = signal<Record<DiscountDirection, boolean>>({ Sales: false, Purchase: false });

  private readonly customers = signal<Customer[]>([]);
  private readonly groups = signal<CustomerGroup[]>([]);
  private readonly suppliers = signal<Supplier[]>([]);
  private readonly contracts = signal<CodeLookup[]>([]);
  private readonly categories = signal<CodeLookup[]>([]);
  protected readonly itemOptions = signal<PickerOption[]>([]);

  protected readonly customerOptions = computed(() => this.customers().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  protected readonly groupOptions = computed(() => this.groups().filter((g) => g.isActive).map((g) => ({ id: g.id, label: `${g.code} -- ${g.nameEn}` })));
  protected readonly supplierOptions = computed(() => this.suppliers().map((s) => ({ id: s.id, label: `${s.code} -- ${s.name}` })));
  protected readonly contractOptions = computed(() => this.contracts().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  protected readonly categoryOptions = computed(() => this.categories().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  protected readonly activeSetOptions = computed(() =>
    this.ruleSets()
      .filter((s) => s.isActive)
      .map((s) => ({ id: s.id, label: `${s.code} -- ${s.nameEn} (${s.kind})` })),
  );

  protected readonly policyForms: Record<DiscountDirection, PolicyForm> = {
    Sales: createPolicyForm(this.formBuilder),
    Purchase: createPolicyForm(this.formBuilder),
  };

  protected readonly ruleSetForm = this.formBuilder.nonNullable.group({
    code: ['', [Validators.required, Validators.maxLength(32)]],
    nameEn: ['', [Validators.required, Validators.maxLength(200)]],
    nameAr: ['', Validators.maxLength(200)],
    kind: ['Promotion' as DiscountKind, Validators.required],
    direction: ['Sales' as DiscountDirection, Validators.required],
    application: ['Automatic' as DiscountApplication, Validators.required],
    effectiveFrom: [today(), Validators.required],
    effectiveTo: [''],
    customerId: [null as string | null],
    customerGroupId: [null as string | null],
    supplierId: [null as string | null],
    contractId: [null as string | null],
  });

  protected readonly ruleForm = this.formBuilder.nonNullable.group({
    ruleSetId: [null as string | null, Validators.required],
    stage: ['Line' as DiscountStage, Validators.required],
    valueType: ['Percentage' as InvoiceDiscountType, Validators.required],
    value: ['', [Validators.required, Validators.min(0.0001)]],
    itemId: [null as string | null],
    itemCategoryId: [null as string | null],
    minimumQuantity: ['0', Validators.min(0)],
    minimumAmount: ['0', Validators.min(0)],
  });

  protected readonly ruleSetDirection = toSignal(this.ruleSetForm.controls.direction.valueChanges, { initialValue: 'Sales' as DiscountDirection });
  private readonly ruleSetKind = toSignal(this.ruleSetForm.controls.kind.valueChanges, { initialValue: 'Promotion' as DiscountKind });
  protected readonly kindHint = computed(() => KIND_HINTS[this.ruleSetKind()]);
  protected readonly ruleStage = toSignal(this.ruleForm.controls.stage.valueChanges, { initialValue: 'Line' as DiscountStage });
  protected readonly ruleValueType = toSignal(this.ruleForm.controls.valueType.valueChanges, { initialValue: 'Percentage' as InvoiceDiscountType });

  constructor() {
    this.loadRuleSets();
    this.loadPolicies();
    this.customerService.list(false).subscribe((customers) => this.customers.set(customers));
    this.customerService.listGroups(false).subscribe((groups) => this.groups.set(groups));
    this.supplierService.list(false).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.discountService.listContracts().subscribe((contracts) => this.contracts.set(contracts));
    this.discountService.listItemCategories().subscribe((categories) => this.categories.set(categories));
    this.itemLookupService.list().subscribe((page) => this.itemOptions.set(page.items.map((i) => ({ id: i.id, label: `${i.code} -- ${i.name}` }))));

    // A sales discount cannot name a supplier nor a purchase discount a customer; clear what no longer applies.
    this.ruleSetForm.controls.direction.valueChanges.subscribe((direction) =>
      this.ruleSetForm.patchValue(direction === 'Sales' ? { supplierId: null } : { customerId: null, customerGroupId: null }),
    );
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadRuleSets();
  }

  protected scopeLabel(set: DiscountRuleSet): string {
    const parts = [
      set.customerCode && `customer ${set.customerCode}`,
      set.customerGroupCode && `group ${set.customerGroupCode}`,
      set.supplierCode && `supplier ${set.supplierCode}`,
      set.contractCode && `contract ${set.contractCode}`,
    ].filter(Boolean);

    return parts.length ? parts.join(', ') : 'Everyone';
  }

  protected ruleLabel(rule: DiscountRule): string {
    const value = rule.valueType === 'Percentage' ? `${rule.value}%` : rule.value.toFixed(2);
    const target = rule.itemCode ?? rule.itemCategoryCode;
    const tier = rule.stage === 'Invoice' ? (rule.minimumAmount > 0 ? `from ${rule.minimumAmount}` : '') : rule.minimumQuantity > 0 ? `from ${rule.minimumQuantity} units` : '';

    return [rule.stage, value, target, tier].filter(Boolean).join(' · ');
  }

  protected savePolicy(direction: DiscountDirection): void {
    const form = this.policyForms[direction];

    if (form.invalid) {
      return;
    }

    this.discountService.setPolicy(direction, form.getRawValue()).subscribe({
      next: () => {
        this.toastService.success(`${direction} calculation order saved.`);
        this.loadPolicies();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to save the calculation order.'),
    });
  }

  protected createRuleSet(): void {
    if (this.ruleSetForm.invalid) {
      return;
    }

    const value = this.ruleSetForm.getRawValue();
    this.creatingSet.set(true);

    this.discountService
      .createRuleSet(
        {
          ...value,
          nameAr: value.nameAr || null,
          effectiveTo: value.effectiveTo || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: ({ id }) => {
          this.createRuleSetDialogOpen.set(false);
          this.toastService.success('Discount rule set created -- now add its rules.');
          this.ruleSetForm.reset({ kind: value.kind, direction: value.direction, application: value.application, effectiveFrom: today() });
          this.ruleForm.patchValue({ ruleSetId: id });
          this.creatingSet.set(false);
          this.loadRuleSets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create discount rule set.');
          this.creatingSet.set(false);
        },
      });
  }

  protected addRule(): void {
    if (this.ruleForm.invalid) {
      return;
    }

    const value = this.ruleForm.getRawValue();

    if (value.ruleSetId === null) {
      return;
    }

    const isInvoice = value.stage === 'Invoice';
    this.addingRule.set(true);

    this.discountService
      .addRule(
        value.ruleSetId,
        {
          stage: value.stage,
          valueType: value.valueType,
          value: Number(value.value),
          itemId: isInvoice ? null : value.itemId,
          itemCategoryId: isInvoice ? null : value.itemCategoryId,
          minimumQuantity: isInvoice ? 0 : Number(value.minimumQuantity),
          minimumAmount: isInvoice ? Number(value.minimumAmount) : 0,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.addRuleDialogOpen.set(false);
          this.toastService.success('Rule added.');
          this.ruleForm.reset({ ruleSetId: value.ruleSetId, stage: value.stage, valueType: value.valueType, minimumQuantity: '0', minimumAmount: '0' });
          this.addingRule.set(false);
          this.loadRuleSets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to add rule.');
          this.addingRule.set(false);
        },
      });
  }

  protected toggleActive(set: DiscountRuleSet): void {
    this.discountService.setRuleSetActive(set.id, !set.isActive).subscribe({
      next: () => {
        this.toastService.success(set.isActive ? 'Discount deactivated.' : 'Discount activated.');
        this.loadRuleSets();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update discount.'),
    });
  }

  private loadPolicies(): void {
    this.discountService.listPolicies().subscribe((policies: DiscountCalculationPolicy[]) => {
      for (const policy of policies) {
        this.policyForms[policy.direction].reset({
          firstStage: policy.firstStage,
          secondStage: policy.secondStage,
          thirdStage: policy.thirdStage,
          taxBase: policy.taxBase,
        });
      }

      this.policyConfigured.set({
        Sales: policies.some((p) => p.direction === 'Sales' && p.isConfigured),
        Purchase: policies.some((p) => p.direction === 'Purchase' && p.isConfigured),
      });
    });
  }

  private loadRuleSets(): void {
    this.discountService.listRuleSets({ includeInactive: this.showInactive() }).subscribe((sets) => this.ruleSets.set(sets));
  }
}
