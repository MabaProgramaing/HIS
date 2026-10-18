import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, FormsModule, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AppShellLayoutComponent, InputComponent, SelectComponent, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  return localDateKey();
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

/** Every kind, in picker order; its label and hint are `discounts.kind.<Kind>` / `discounts.kindHint.<Kind>`. */
const KINDS: DiscountKind[] = [
  'Customer',
  'CustomerGroup',
  'Supplier',
  'Item',
  'Quantity',
  'Volume',
  'Wholesale',
  'Seasonal',
  'Promotion',
  'Coupon',
  'Contract',
];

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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="disc-page">
        <header class="disc-page__header">
          <div>
            <h1>{{ 'discounts.title' | translate }}</h1>
            <p class="disc-page__subtitle">
              {{ 'discounts.subtitle' | translate }}
            </p>
          </div>
          <p-button [label]="'discounts.newRuleSet' | translate" icon="pi pi-plus" (onClick)="createRuleSetDialogOpen.set(true)" />
          <p-button [label]="'discounts.addRule' | translate" icon="pi pi-plus" (onClick)="addRuleDialogOpen.set(true)" />
        </header>

        <p-card [header]="'discounts.calculationOrder' | translate">
          @for (direction of directions(); track direction.id) {
            <div class="disc-page__policy" [formGroup]="policyForms[direction.id]">
              <span class="disc-page__policy-name">{{ direction.label }}</span>
              <gl-select [label]="'discounts.policy.first' | translate" formControlName="firstStage" [options]="stages()" optionLabel="label" optionValue="id" />
              <gl-select [label]="'discounts.policy.second' | translate" formControlName="secondStage" [options]="stages()" optionLabel="label" optionValue="id" />
              <gl-select [label]="'discounts.policy.third' | translate" formControlName="thirdStage" [options]="stages()" optionLabel="label" optionValue="id" />
              <gl-select [label]="'discounts.policy.tax' | translate" formControlName="taxBase" [options]="taxBases()" optionLabel="label" optionValue="id" />
              <p-button
                [label]="(policyConfigured()[direction.id] ? 'common.save' : 'discounts.policy.saveUsingDefault') | translate"
                severity="secondary"
                [disabled]="policyForms[direction.id].invalid"
                (onClick)="savePolicy(direction.id)"
              />
            </div>
          }
        </p-card>

        <p-dialog [header]="'discounts.newRuleSet' | translate" [modal]="true" [(visible)]="createRuleSetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="ruleSetForm" (ngSubmit)="createRuleSet()" class="disc-page__form">
            <div class="disc-page__row">
              <gl-input [label]="'common.code' | translate" [required]="true" formControlName="code" />
              <gl-input [label]="'discounts.form.nameEn' | translate" [required]="true" formControlName="nameEn" />
              <gl-input [label]="'discounts.form.nameAr' | translate" formControlName="nameAr" />
              <gl-select [label]="'discounts.form.kind' | translate" [required]="true" formControlName="kind" [options]="kinds()" optionLabel="label" optionValue="id" />
            </div>
            <p class="disc-page__muted">{{ kindHint() | translate }}</p>
            <div class="disc-page__row">
              <gl-select [label]="'discounts.form.direction' | translate" [required]="true" formControlName="direction" [options]="directions()" optionLabel="label" optionValue="id" />
              <gl-select [label]="'discounts.form.applies' | translate" [required]="true" formControlName="application" [options]="applications()" optionLabel="label" optionValue="id" />
              <gl-input [label]="'discounts.form.effectiveFrom' | translate" type="date" [required]="true" formControlName="effectiveFrom" />
              <gl-input [label]="'discounts.form.effectiveTo' | translate" type="date" formControlName="effectiveTo" />
            </div>
            <div class="disc-page__row">
              @if (ruleSetDirection() === 'Sales') {
                <gl-select [label]="'common.customer' | translate" formControlName="customerId" [options]="customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'discounts.form.anyCustomer' | translate" />
                <gl-select [label]="'discounts.form.customerGroup' | translate" formControlName="customerGroupId" [options]="groupOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'discounts.form.anyGroup' | translate" />
              } @else {
                <gl-select [label]="'common.supplier' | translate" formControlName="supplierId" [options]="supplierOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'discounts.form.anySupplier' | translate" />
              }
              <gl-select [label]="'discounts.form.contract' | translate" formControlName="contractId" [options]="contractOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'discounts.form.anyContract' | translate" />
            </div>
            <div class="disc-page__form-actions">
              <p-button type="submit" [loading]="creatingSet()" [disabled]="ruleSetForm.invalid" [label]="'discounts.form.createRuleSet' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-dialog [header]="'discounts.addRule' | translate" [modal]="true" [(visible)]="addRuleDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="disc-page__subtitle">{{ 'discounts.addRuleHint' | translate }}</p>
          <form [formGroup]="ruleForm" (ngSubmit)="addRule()" class="disc-page__form">
            <div class="disc-page__row">
              <gl-select [label]="'discounts.rule.ruleSet' | translate" [required]="true" formControlName="ruleSetId" [options]="activeSetOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'discounts.rule.selectRuleSet' | translate" />
              <gl-select [label]="'discounts.rule.stage' | translate" [required]="true" formControlName="stage" [options]="stages()" optionLabel="label" optionValue="id" />
              <gl-select [label]="'discounts.rule.valueType' | translate" [required]="true" formControlName="valueType" [options]="valueTypes()" optionLabel="label" optionValue="id" />
              <gl-input [label]="(ruleValueType() === 'Percentage' ? 'discounts.rule.discountPercent' : 'discounts.rule.discountAmount') | translate" type="number" [required]="true" formControlName="value" />
            </div>
            <div class="disc-page__row">
              @if (ruleStage() === 'Invoice') {
                <gl-input [label]="'discounts.rule.minimumInvoiceAmount' | translate" type="number" formControlName="minimumAmount" />
              } @else {
                <gl-select [label]="'discounts.rule.item' | translate" formControlName="itemId" [options]="itemOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'discounts.rule.anyItem' | translate" />
                <gl-select [label]="'discounts.rule.itemCategory' | translate" formControlName="itemCategoryId" [options]="categoryOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'discounts.rule.anyCategory' | translate" />
                <gl-input [label]="'discounts.rule.minimumQuantity' | translate" type="number" formControlName="minimumQuantity" />
              }
            </div>
            <div class="disc-page__form-actions">
              <p-button type="submit" [loading]="addingRule()" [disabled]="ruleForm.invalid" [label]="'discounts.addRule' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-card>
          <ng-template #header>
            <div class="disc-page__card-header">
              <span class="disc-page__card-title">{{ 'discounts.ruleSets' | translate }}</span>
              <label class="disc-page__toggle" for="disc-show-inactive">
                <p-checkbox inputId="disc-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                {{ 'common.showInactive' | translate }}
              </label>
            </div>
          </ng-template>

          @if (ruleSets().length === 0) {
            <div class="disc-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'discounts.empty' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'discounts.emptyHint' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="ruleSets()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'discounts.form.kind' | translate }}</th>
                  <th>{{ 'discounts.form.applies' | translate }}</th>
                  <th>{{ 'discounts.col.effective' | translate }}</th>
                  <th>{{ 'discounts.col.scope' | translate }}</th>
                  <th>{{ 'discounts.col.rules' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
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
                  <td>{{ ('discounts.kind.' + set.kind) | translate }}<span class="disc-page__muted">{{ ('discounts.direction.' + set.direction) | translate }}</span></td>
                  <td>{{ (set.application === 'Automatic' ? 'discounts.application.Automatic' : 'discounts.whenPicked') | translate }}</td>
                  <td>{{ set.effectiveFrom }} &ndash; {{ set.effectiveTo || ('discounts.openEnded' | translate) }}</td>
                  <td>{{ scopeLabel(set) }}</td>
                  <td>
                    <div class="disc-page__rules">
                      @for (rule of set.rules; track rule.id) {
                        <p-tag severity="secondary" [value]="ruleLabel(rule)" />
                      } @empty {
                        <span class="disc-page__muted">{{ 'discounts.noRules' | translate }}</span>
                      }
                    </div>
                  </td>
                  <td><p-tag [severity]="set.isActive ? 'success' : 'secondary'" [value]="(set.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td>
                    <p-button severity="secondary" [text]="true" [label]="(set.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(set)" />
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
  private readonly translate = inject(TranslateService);

  protected readonly createRuleSetDialogOpen = signal(false);
  protected readonly addRuleDialogOpen = signal(false);
  /** `{ id, label }` options for an enum, labelled from `discounts.<group>.<id>`; re-built on a language switch. */
  private options<T extends string>(group: string, ids: T[]) {
    return computed(() => {
      this.translate.currentLang();
      return ids.map((id) => ({ id, label: this.translate.instant(`discounts.${group}.${id}`) as string }));
    });
  }

  protected readonly directions = this.options<DiscountDirection>('direction', ['Sales', 'Purchase']);
  protected readonly stages = this.options<DiscountStage>('stage', ['Line', 'Item', 'Invoice']);
  protected readonly taxBases = this.options<DiscountTaxBase>('taxBase', ['AfterDiscount', 'BeforeDiscount']);
  protected readonly applications = this.options<DiscountApplication>('application', ['Automatic', 'OnRequest']);
  protected readonly valueTypes = this.options<InvoiceDiscountType>('valueType', ['Percentage', 'FixedAmount']);
  protected readonly kinds = this.options<DiscountKind>('kind', KINDS);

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
  protected readonly kindHint = computed(() => `discounts.kindHint.${this.ruleSetKind()}`);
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
      set.customerCode && this.translate.instant('discounts.scope.customer', { code: set.customerCode }),
      set.customerGroupCode && this.translate.instant('discounts.scope.group', { code: set.customerGroupCode }),
      set.supplierCode && this.translate.instant('discounts.scope.supplier', { code: set.supplierCode }),
      set.contractCode && this.translate.instant('discounts.scope.contract', { code: set.contractCode }),
    ].filter(Boolean);

    return parts.length ? parts.join(this.translate.instant('discounts.scope.separator')) : this.translate.instant('discounts.scope.everyone');
  }

  protected ruleLabel(rule: DiscountRule): string {
    const value = rule.valueType === 'Percentage' ? `${rule.value}%` : rule.value.toFixed(2);
    const target = rule.itemCode ?? rule.itemCategoryCode;
    const tier =
      rule.stage === 'Invoice'
        ? rule.minimumAmount > 0
          ? this.translate.instant('discounts.tier.fromAmount', { amount: rule.minimumAmount })
          : ''
        : rule.minimumQuantity > 0
          ? this.translate.instant('discounts.tier.fromUnits', { count: rule.minimumQuantity })
          : '';

    return [this.translate.instant(`discounts.stageShort.${rule.stage}`), value, target, tier].filter(Boolean).join(' · ');
  }

  protected savePolicy(direction: DiscountDirection): void {
    const form = this.policyForms[direction];

    if (form.invalid) {
      return;
    }

    this.discountService.setPolicy(direction, form.getRawValue()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(`discounts.toast.policySaved.${direction}`));
        this.loadPolicies();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('discounts.toast.policySaveFailed')),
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
          this.toastService.success(this.translate.instant('discounts.toast.ruleSetCreated'));
          this.ruleSetForm.reset({ kind: value.kind, direction: value.direction, application: value.application, effectiveFrom: today() });
          this.ruleForm.patchValue({ ruleSetId: id });
          this.creatingSet.set(false);
          this.loadRuleSets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('discounts.toast.ruleSetCreateFailed'));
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
          this.toastService.success(this.translate.instant('discounts.toast.ruleAdded'));
          this.ruleForm.reset({ ruleSetId: value.ruleSetId, stage: value.stage, valueType: value.valueType, minimumQuantity: '0', minimumAmount: '0' });
          this.addingRule.set(false);
          this.loadRuleSets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('discounts.toast.ruleAddFailed'));
          this.addingRule.set(false);
        },
      });
  }

  protected toggleActive(set: DiscountRuleSet): void {
    this.discountService.setRuleSetActive(set.id, !set.isActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(set.isActive ? 'discounts.toast.deactivated' : 'discounts.toast.activated'));
        this.loadRuleSets();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('discounts.toast.updateFailed')),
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
