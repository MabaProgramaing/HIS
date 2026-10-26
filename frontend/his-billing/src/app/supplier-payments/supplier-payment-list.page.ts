import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  ToastService,
  localDateKey,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { PurchaseInvoice } from '../purchase-invoices/purchase-invoice.models';
import { PurchaseInvoiceService } from '../purchase-invoices/purchase-invoice.service';
import { Currency } from '../currencies/currency.models';
import { Company, CompanyService } from '../shared/company.service';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { SupplierPayment } from './supplier-payment.models';
import { SupplierPaymentService } from './supplier-payment.service';
import { Branch } from '../branches/branch.models';
import { BranchService } from '../branches/branch.service';

function today(): string {
  return localDateKey();
}

function balanceOf(invoice: PurchaseInvoice): number {
  return invoice.amount - invoice.amountPaid;
}

interface AllocationRow {
  invoice: PurchaseInvoice;
  selected: boolean;
  amount: number;
}

@Component({
  selector: 'his-billing-supplier-payment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="spay-page">
        <header class="spay-page__header">
          <div>
            <h1>{{ 'supplierPayments.title' | translate }}</h1>
            <p class="spay-page__subtitle">{{ 'supplierPayments.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'supplierPayments.recordPayment' | translate" icon="pi pi-plus" [disabled]="selectedSupplierId() === null" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-card [header]="'supplierPayments.contextTitle' | translate">
          <p class="spay-page__subtitle">{{ 'supplierPayments.contextHint' | translate }}</p>
          <div class="spay-page__form">
            <div class="spay-page__row">
              <label class="spay-page__field">
                {{ 'common.supplier' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select [options]="suppliers()" optionLabel="code" optionValue="id" [placeholder]="'supplierPayments.selectSupplier' | translate" [ngModel]="selectedSupplierId()" (ngModelChange)="onSupplierChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="spay-page__field">
                {{ 'supplierPayments.fiscalYear' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'supplierPayments.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
            <pf-dynamic-form [definition]="contextDefinition()" [form]="contextForm" />
          </div>
        </p-card>

        <p-dialog [header]="'supplierPayments.recordPayment' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form (ngSubmit)="save()" class="spay-page__form">

            @if (selectedSupplierId() !== null) {
              @if (allocationRows().length === 0) {
                <p class="spay-page__no-invoices">{{ 'supplierPayments.noInvoices' | translate }}</p>
              } @else {
                <table class="spay-page__allocations">
                  <thead>
                    <tr>
                      <th></th>
                      <th>{{ 'supplierPayments.invoice' | translate }}</th>
                      <th>{{ 'common.currency' | translate }}</th>
                      <th>{{ 'common.balance' | translate }}</th>
                      <th>{{ 'supplierPayments.amountToApply' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (row of allocationRows(); track row.invoice.id) {
                      <tr>
                        <td><p-checkbox [ngModel]="row.selected" (ngModelChange)="toggleRow(row, $event)" [binary]="true" [ngModelOptions]="{ standalone: true }" /></td>
                        <td>{{ row.invoice.number }}</td>
                        <td>{{ row.invoice.currencyCode ?? baseCurrencyCode() }}</td>
                        <td>{{ balanceOf(row.invoice) | number: '1.2-2' }}</td>
                        <td>
                          <input pInputText type="number" min="0.01" [max]="balanceOf(row.invoice)" step="0.01" [ngModel]="row.amount" (ngModelChange)="setRowAmount(row, $event)" [ngModelOptions]="{ standalone: true }" [disabled]="!row.selected" />
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              }
            }

            <pf-dynamic-form [definition]="paymentDateDefinition()" [form]="paymentForm" />
            @if (foreignCurrency(); as currency) {
              <p class="spay-page__hint">{{ 'supplierPayments.exchangeRateHint' | translate }}</p>
              <pf-dynamic-form [definition]="exchangeRateDefinition(currency)" [form]="paymentForm" />
            }
            <pf-dynamic-form [definition]="paymentReferenceDefinition()" [form]="paymentForm" />
            <p class="spay-page__hint">{{ 'supplierPayments.referenceHint' | translate }}</p>
            @if (branches().length > 0) {
              <pf-dynamic-form [definition]="branchDefinition()" [form]="paymentForm" />
            }
            <pf-dynamic-form [definition]="paymentDescriptionDefinition()" [form]="paymentForm" />
            <div class="spay-page__form-actions">
              <span class="spay-page__total">{{ 'supplierPayments.totalLabel' | translate: { total: (selectedTotal() | number: '1.2-2') } }}</span>
              <p-button type="submit" [loading]="recording()" [disabled]="!paymentFormState.valid() || !contextFormState.valid() || selectedTotal() === 0" [label]="'supplierPayments.recordPayment' | translate" />
            </div>
          </form>
        </p-dialog>

        @if (selectedSupplierId() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'supplierPayments.recordAdvanceTitle' | translate" icon="pi pi-plus" (onClick)="saveAdvanceDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'supplierPayments.recordAdvanceTitle' | translate" [modal]="true" [(visible)]="saveAdvanceDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="spay-page__subtitle">{{ 'supplierPayments.advanceHint' | translate }}</p>
            <form (ngSubmit)="saveAdvance()" class="spay-page__form">
              @if (activeCompanies().length > 0) {
                <pf-dynamic-form [definition]="advanceCompanyDefinition()" [form]="advanceForm" />
              }
              <pf-dynamic-form [definition]="advanceDefinition()" [form]="advanceForm" />
              <div class="spay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recordingAdvance()" [disabled]="!advanceFormState.valid() || !contextFormState.valid()" [label]="'supplierPayments.recordAdvance' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        }

        @if (creditPayments().length > 0) {
          <div class="billing-actions-row">
            <p-button [label]="'supplierPayments.applyCreditTitle' | translate" icon="pi pi-plus" (onClick)="saveCreditDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'supplierPayments.applyCreditTitle' | translate" [modal]="true" [(visible)]="saveCreditDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="spay-page__subtitle">{{ 'supplierPayments.applyCreditHint' | translate }}</p>
            <form (ngSubmit)="saveCredit()" class="spay-page__form">
              <pf-dynamic-form [definition]="creditDefinition()" [form]="creditForm" />
              <div class="spay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="applyingCredit()" [disabled]="!creditFormState.valid()" [label]="'supplierPayments.applyCredit' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <div class="billing-actions-row">
            <p-button [label]="'supplierPayments.refundCredit' | translate" icon="pi pi-plus" (onClick)="saveRefundDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'supplierPayments.refundCredit' | translate" [modal]="true" [(visible)]="saveRefundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="spay-page__subtitle">{{ 'supplierPayments.refundCreditHint' | translate }}</p>
            <form (ngSubmit)="saveRefund()" class="spay-page__form">
              <pf-dynamic-form [definition]="refundDefinition()" [form]="refundForm" />
              <div class="spay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="refundingCredit()" [disabled]="!refundFormState.valid()" [label]="'supplierPayments.refundCredit' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        }

        <gl-data-table
          [items]="payments()"
          [columns]="paymentColumns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'supplierPayments.payments' | translate"
          [rowActions]="paymentRowActions()"
        >
          <ng-template glCell="supplier" let-payment>{{ payment.supplierCode }} -- {{ payment.supplierName }}</ng-template>
          <ng-template glCell="invoices" let-payment>
            {{ invoiceListLabel(payment) || (payment.unappliedAmount > 0 ? ('supplierPayments.onAccount' | translate) : '') }}
          </ng-template>
          <ng-template glCell="amount" let-payment>
            {{ payment.amount | number: '1.2-2' }} {{ payment.currencyCode ?? baseCurrencyCode() }}
            @if (payment.realizedExchangeDifference !== 0) {
              <span class="spay-page__on-account">{{ (payment.realizedExchangeDifference > 0 ? 'supplierPayments.fxGain' : 'supplierPayments.fxLoss') | translate: { amount: ((payment.realizedExchangeDifference < 0 ? -payment.realizedExchangeDifference : payment.realizedExchangeDifference) | number: '1.2-2'), currency: baseCurrencyCode() } }}</span>
            }
            @if (payment.unappliedAmount > 0) {
              <span class="spay-page__on-account">{{ 'supplierPayments.onAccountAmount' | translate: { amount: (payment.unappliedAmount | number: '1.2-2') } }}</span>
            }
          </ng-template>
          <ng-template glCell="status" let-payment>
            <p-tag [severity]="statusSeverity(payment.status)" [value]="('supplierPayments.status.' + payment.status) | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-payment-list.page.scss',
})
export class SupplierPaymentListPage {
  private readonly supplierPaymentService = inject(SupplierPaymentService);
  private readonly currencyService = inject(CurrencyService);
  private readonly companyService = inject(CompanyService);
  private readonly supplierService = inject(SupplierService);
  private readonly purchaseInvoiceService = inject(PurchaseInvoiceService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly saveAdvanceDialogOpen = signal(false);
  protected readonly saveCreditDialogOpen = signal(false);
  protected readonly saveRefundDialogOpen = signal(false);
  protected readonly payments = signal<SupplierPayment[]>([]);
  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedSupplierId = signal<string | null>(null);
  protected readonly allocationRows = signal<AllocationRow[]>([]);
  protected readonly recording = signal(false);

  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly selectedTotal = computed(() =>
    this.allocationRows()
      .filter((r) => r.selected)
      .reduce((sum, r) => sum + r.amount, 0),
  );

  protected readonly postingAccountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));
  protected readonly branchOptions = computed<readonly FieldOption[]>(() => this.branches().map((b) => ({ id: b.id, label: b.code })));
  protected readonly activeCompanyOptions = computed<readonly FieldOption[]>(() => this.activeCompanies().map((c) => ({ id: c.id, label: c.code })));
  protected readonly creditPaymentOptions = computed<readonly FieldOption[]>(() => this.creditPayments().map((p) => ({ id: p.id, label: this.creditPaymentLabel(p) })));
  protected readonly eligibleInvoiceOptions = computed<readonly FieldOption[]>(() => this.eligibleInvoices().map((i) => ({ id: i.id, label: i.number })));

  private static readonly CONTEXT_FIELDS: readonly FieldDefinition[] = [
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'cashAccountId', fieldType: 'select', required: true },
  ];

  protected readonly contextForm = buildFormGroup({ id: 'supplier-payment-context', fields: SupplierPaymentListPage.CONTEXT_FIELDS });
  protected readonly contextFormState = trackFormInstanceState(this.contextForm);

  protected readonly contextDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-context',
      fields: [
        { ...SupplierPaymentListPage.CONTEXT_FIELDS[0], label: this.translate.instant('supplierPayments.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('supplierPayments.selectPeriod') } },
        { ...SupplierPaymentListPage.CONTEXT_FIELDS[1], label: this.translate.instant('supplierPayments.cashBankAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('supplierPayments.selectAccount') } },
      ],
    };
  });

  private static readonly PAYMENT_DATE_FIELD: FieldDefinition = { key: 'paymentDate', fieldType: 'date', required: true };
  private static readonly EXCHANGE_RATE_FIELD: FieldDefinition = { key: 'exchangeRate', fieldType: 'number' };
  private static readonly PAYMENT_REFERENCE_FIELD: FieldDefinition = { key: 'paymentReference', fieldType: 'text', props: { maxLength: 64 } };
  private static readonly BRANCH_FIELD: FieldDefinition = { key: 'branchId', fieldType: 'select' };
  private static readonly PAYMENT_DESCRIPTION_FIELD: FieldDefinition = { key: 'description', fieldType: 'text' };

  protected readonly paymentForm = buildFormGroup(
    {
      id: 'supplier-payment',
      fields: [
        SupplierPaymentListPage.PAYMENT_DATE_FIELD,
        SupplierPaymentListPage.EXCHANGE_RATE_FIELD,
        SupplierPaymentListPage.PAYMENT_REFERENCE_FIELD,
        SupplierPaymentListPage.BRANCH_FIELD,
        SupplierPaymentListPage.PAYMENT_DESCRIPTION_FIELD,
      ],
    },
    { paymentDate: today() },
  );
  protected readonly paymentFormState = trackFormInstanceState(this.paymentForm);

  protected readonly paymentDateDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'supplier-payment-date', fields: [{ ...SupplierPaymentListPage.PAYMENT_DATE_FIELD, label: this.translate.instant('supplierPayments.paymentDate') }] };
  });

  protected exchangeRateDefinition(currency: string): FormDefinition {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-exchange-rate',
      fields: [{ ...SupplierPaymentListPage.EXCHANGE_RATE_FIELD, label: this.translate.instant('supplierPayments.exchangeRateLabel', { from: currency, to: this.baseCurrencyCode() }), props: { placeholder: this.translate.instant('supplierPayments.recordedRatePlaceholder') } }],
    };
  }

  protected readonly paymentReferenceDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'supplier-payment-reference', fields: [{ ...SupplierPaymentListPage.PAYMENT_REFERENCE_FIELD, label: this.translate.instant('supplierPayments.referenceLabel') }] };
  });

  protected readonly branchDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-branch',
      fields: [{ ...SupplierPaymentListPage.BRANCH_FIELD, label: this.translate.instant('common.branch'), props: { options: this.branchOptions(), showClear: true, placeholder: this.translate.instant('supplierPayments.noBranch') } }],
    };
  });

  protected readonly paymentDescriptionDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'supplier-payment-description', fields: [{ ...SupplierPaymentListPage.PAYMENT_DESCRIPTION_FIELD, label: this.translate.instant('common.description') }] };
  });

  protected readonly recordingAdvance = signal(false);

  private static readonly ADVANCE_COMPANY_FIELD: FieldDefinition = { key: 'companyId', fieldType: 'select' };
  private static readonly ADVANCE_FIELDS: readonly FieldDefinition[] = [
    { key: 'advanceAccountId', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'paymentReference', fieldType: 'text', props: { maxLength: 64 } },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly advanceForm = buildFormGroup({ id: 'supplier-payment-advance', fields: [SupplierPaymentListPage.ADVANCE_COMPANY_FIELD, ...SupplierPaymentListPage.ADVANCE_FIELDS] });
  protected readonly advanceFormState = trackFormInstanceState(this.advanceForm);

  protected readonly advanceCompanyDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-advance-company',
      fields: [{ ...SupplierPaymentListPage.ADVANCE_COMPANY_FIELD, label: this.translate.instant('supplierPayments.company'), props: { options: this.activeCompanyOptions(), showClear: true, placeholder: this.translate.instant('supplierPayments.noCompany') } }],
    };
  });

  protected readonly advanceDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-advance',
      fields: [
        { ...SupplierPaymentListPage.ADVANCE_FIELDS[0], label: this.translate.instant('supplierPayments.advanceAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('supplierPayments.selectAccount') } },
        { ...SupplierPaymentListPage.ADVANCE_FIELDS[1], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
        { ...SupplierPaymentListPage.ADVANCE_FIELDS[2], label: this.translate.instant('supplierPayments.referenceLabel') },
        { ...SupplierPaymentListPage.ADVANCE_FIELDS[3], label: this.translate.instant('common.description') },
      ],
    };
  });

  protected readonly applyingCredit = signal(false);
  protected readonly eligibleInvoices = computed(() => this.allocationRows().map((r) => r.invoice));
  protected readonly creditPayments = computed(() =>
    this.payments().filter((p) => p.supplierId === this.selectedSupplierId() && p.status === 'Posted' && p.remainingCredit > 0),
  );

  private static readonly CREDIT_FIELDS: readonly FieldDefinition[] = [
    { key: 'sourcePaymentId', fieldType: 'select', required: true },
    { key: 'purchaseInvoiceId', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
  ];

  protected readonly creditForm = buildFormGroup({ id: 'supplier-payment-credit', fields: SupplierPaymentListPage.CREDIT_FIELDS });
  protected readonly creditFormState = trackFormInstanceState(this.creditForm);

  protected readonly creditDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-credit',
      fields: [
        { ...SupplierPaymentListPage.CREDIT_FIELDS[0], label: this.translate.instant('supplierPayments.sourceAdvance'), props: { options: this.creditPaymentOptions(), placeholder: this.translate.instant('supplierPayments.selectAdvance') } },
        { ...SupplierPaymentListPage.CREDIT_FIELDS[1], label: this.translate.instant('supplierPayments.invoice'), props: { options: this.eligibleInvoiceOptions(), placeholder: this.translate.instant('supplierPayments.selectInvoice') } },
        { ...SupplierPaymentListPage.CREDIT_FIELDS[2], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
      ],
    };
  });

  protected readonly refundingCredit = signal(false);

  private static readonly REFUND_FIELDS: readonly FieldDefinition[] = [
    { key: 'sourcePaymentId', fieldType: 'select', required: true },
    { key: 'cashAccountId', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
  ];

  protected readonly refundForm = buildFormGroup({ id: 'supplier-payment-refund', fields: SupplierPaymentListPage.REFUND_FIELDS });
  protected readonly refundFormState = trackFormInstanceState(this.refundForm);

  protected readonly refundDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier-payment-refund',
      fields: [
        { ...SupplierPaymentListPage.REFUND_FIELDS[0], label: this.translate.instant('supplierPayments.sourceAdvance'), props: { options: this.creditPaymentOptions(), placeholder: this.translate.instant('supplierPayments.selectAdvance') } },
        { ...SupplierPaymentListPage.REFUND_FIELDS[1], label: this.translate.instant('supplierPayments.cashBankAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('supplierPayments.selectAccount') } },
        { ...SupplierPaymentListPage.REFUND_FIELDS[2], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    inject(BranchService).list().subscribe((branches) => this.branches.set(branches));
    this.loadPayments();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.supplierService.list(false).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected balanceOf = balanceOf;

  protected companyCode(companyId: string | null): string {
    return companyId === null ? '--' : (this.companies().find((c) => c.id === companyId)?.code ?? '?');
  }

  protected readonly currencies = signal<Currency[]>([]);
  protected readonly companies = signal<Company[]>([]);
  protected readonly branches = signal<Branch[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  protected readonly baseCurrencyCode = computed(() => this.currencies().find((c) => c.isBaseCurrency)?.code ?? '');
  /** The foreign currency the checked invoices are in, if any -- the payment moves in their currency. */
  protected readonly foreignCurrency = computed(() =>
    this.allocationRows().find((r) => r.selected && r.invoice.exchangeRateSource !== null)?.invoice.currencyCode ?? null,
  );

  protected readonly paymentColumns = computed<DataTableColumn<SupplierPayment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('supplierPayments.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'reference', header: this.translate.instant('common.reference'), cell: (row) => row.paymentReference ?? '—' },
      { key: 'supplier', header: this.translate.instant('common.supplier'), exportable: false },
      { key: 'company', header: this.translate.instant('supplierPayments.company'), cell: (row) => this.companyCode(row.companyId) },
      { key: 'invoices', header: this.translate.instant('supplierPayments.invoices'), exportable: false },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.paymentDate },
      { key: 'amount', header: this.translate.instant('common.amount'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly paymentRowActions = computed<DataTableRowAction<SupplierPayment>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.cancel'),
        severity: 'danger',
        visible: (row) => row.status === 'Posted',
        onClick: (row) => this.cancel(row),
      },
    ];
  });

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected invoiceListLabel(payment: SupplierPayment): string {
    return payment.allocations.map((a) => a.purchaseInvoiceNumber).join(', ');
  }

  protected creditPaymentLabel(payment: SupplierPayment | undefined): string {
    return payment ? this.translate.instant('supplierPayments.creditRemaining', { number: payment.number, amount: payment.remainingCredit.toFixed(2) }) : '';
  }

  protected statusSeverity(status: SupplierPayment['status']): 'success' | 'danger' {
    return status === 'Cancelled' ? 'danger' : 'success';
  }

  protected async cancel(payment: SupplierPayment): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('supplierPayments.confirmCancel.title'),
      message: this.translate.instant(
        payment.allocations.length === 1 ? 'supplierPayments.confirmCancel.messageOne' : 'supplierPayments.confirmCancel.messageMany',
        { number: payment.number, count: payment.allocations.length },
      ),
      confirmLabel: this.translate.instant('supplierPayments.confirmCancel.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.supplierPaymentService
      .cancel(
        payment.id,
        { fiscalPeriodId: payment.fiscalPeriodId, entryDate: today(), description: `Reversal of ${payment.number}` },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('supplierPayments.toast.cancelled'));
          this.loadPayments();
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('supplierPayments.toast.cancelFailed')),
      });
  }

  protected onSupplierChange(supplierId: string | null): void {
    this.selectedSupplierId.set(supplierId);
    this.allocationRows.set([]);

    if (supplierId === null) {
      return;
    }

    this.purchaseInvoiceService.list(supplierId).subscribe((invoices) => {
      const eligible = invoices.filter((i) => i.status === 'Posted' || i.status === 'PartiallyPaid');
      this.allocationRows.set(eligible.map((invoice) => ({ invoice, selected: false, amount: balanceOf(invoice) })));
    });
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.contextForm.patchValue({ fiscalPeriodId: null });

    if (fiscalYearId) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected toggleRow(row: AllocationRow, selected: boolean): void {
    this.allocationRows.update((rows) => rows.map((r) => (r === row ? { ...r, selected } : r)));
  }

  protected setRowAmount(row: AllocationRow, amount: number): void {
    this.allocationRows.update((rows) => rows.map((r) => (r === row ? { ...r, amount } : r)));
  }

  protected save(): void {
    const supplierId = this.selectedSupplierId();
    const selected = this.allocationRows().filter((r) => r.selected && r.amount > 0);

    if (this.contextForm.invalid || this.paymentForm.invalid || supplierId === null || selected.length === 0) {
      return;
    }

    const context = this.contextForm.getRawValue();
    const value = this.paymentForm.getRawValue();

    if (context.fiscalPeriodId === null || context.cashAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.supplierPaymentService
      .record(
        {
          supplierId,
          fiscalPeriodId: context.fiscalPeriodId,
          paymentDate: value.paymentDate,
          cashAccountId: context.cashAccountId,
          description: value.description || null,
          allocations: selected.map((r) => ({ purchaseInvoiceId: r.invoice.id, amount: r.amount })),
          paymentReference: value.paymentReference || null,
          exchangeRate: value.exchangeRate ? Number(value.exchangeRate) : null,
          branchId: value.branchId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success(this.translate.instant('supplierPayments.toast.recorded'));
          this.paymentForm.patchValue({ description: '', paymentReference: '', exchangeRate: null });
          this.recording.set(false);
          this.loadPayments();
          this.onSupplierChange(supplierId);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('supplierPayments.toast.recordFailed'));
          this.recording.set(false);
        },
      });
  }

  protected saveAdvance(): void {
    const supplierId = this.selectedSupplierId();
    const fiscalPeriodId = this.contextForm.getRawValue().fiscalPeriodId;
    const cashAccountId = this.contextForm.getRawValue().cashAccountId;

    if (this.advanceForm.invalid || supplierId === null || fiscalPeriodId === null || cashAccountId === null) {
      return;
    }

    const value = this.advanceForm.getRawValue();

    if (value.advanceAccountId === null || value.amount === null) {
      return;
    }

    this.recordingAdvance.set(true);

    this.supplierPaymentService
      .recordAdvance(
        {
          supplierId,
          fiscalPeriodId,
          paymentDate: this.paymentForm.getRawValue().paymentDate,
          cashAccountId,
          advanceAccountId: value.advanceAccountId,
          companyId: value.companyId,
          amount: value.amount,
          description: value.description || null,
          paymentReference: value.paymentReference || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveAdvanceDialogOpen.set(false);
          this.toastService.success(this.translate.instant('supplierPayments.toast.advanceRecorded'));
          this.advanceForm.reset({ advanceAccountId: null, amount: null, paymentReference: '', description: '', companyId: null });
          this.recordingAdvance.set(false);
          this.loadPayments();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('supplierPayments.toast.advanceFailed'));
          this.recordingAdvance.set(false);
        },
      });
  }

  protected saveCredit(): void {
    const fiscalPeriodId = this.contextForm.getRawValue().fiscalPeriodId;

    if (this.creditForm.invalid || fiscalPeriodId === null) {
      return;
    }

    const value = this.creditForm.getRawValue();

    if (value.sourcePaymentId === null || value.purchaseInvoiceId === null || value.amount === null) {
      return;
    }

    this.applyingCredit.set(true);

    this.supplierPaymentService
      .applyCredit(
        value.sourcePaymentId,
        { purchaseInvoiceId: value.purchaseInvoiceId, amount: value.amount, fiscalPeriodId, entryDate: today(), description: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveCreditDialogOpen.set(false);
          this.toastService.success(this.translate.instant('supplierPayments.toast.creditApplied'));
          this.creditForm.reset({ sourcePaymentId: null, purchaseInvoiceId: null, amount: null });
          this.applyingCredit.set(false);
          this.loadPayments();

          const supplierId = this.selectedSupplierId();
          if (supplierId !== null) {
            this.onSupplierChange(supplierId);
          }
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('supplierPayments.toast.creditApplyFailed'));
          this.applyingCredit.set(false);
        },
      });
  }

  protected saveRefund(): void {
    const fiscalPeriodId = this.contextForm.getRawValue().fiscalPeriodId;

    if (this.refundForm.invalid || fiscalPeriodId === null) {
      return;
    }

    const value = this.refundForm.getRawValue();

    if (value.sourcePaymentId === null || value.cashAccountId === null || value.amount === null) {
      return;
    }

    this.refundingCredit.set(true);

    this.supplierPaymentService
      .refundCredit(
        value.sourcePaymentId,
        { amount: value.amount, cashAccountId: value.cashAccountId, fiscalPeriodId, entryDate: today(), description: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveRefundDialogOpen.set(false);
          this.toastService.success(this.translate.instant('supplierPayments.toast.creditRefunded'));
          this.refundForm.reset({ sourcePaymentId: null, cashAccountId: null, amount: null });
          this.refundingCredit.set(false);
          this.loadPayments();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('supplierPayments.toast.creditRefundFailed'));
          this.refundingCredit.set(false);
        },
      });
  }

  private loadPayments(): void {
    this.supplierPaymentService.list().subscribe((payments) => this.payments.set(payments));
  }
}
