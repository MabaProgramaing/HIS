import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { Customer } from '../customers/customer.models';
import { CustomerService } from '../customers/customer.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { SalesInvoice } from '../sales-invoices/sales-invoice.models';
import { SalesInvoiceService } from '../sales-invoices/sales-invoice.service';
import { Currency } from '../currencies/currency.models';
import { Company, CompanyService } from '../shared/company.service';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CustomerPayment } from './customer-payment.models';
import { CustomerPaymentService } from './customer-payment.service';
import { Branch } from '../branches/branch.models';
import { BranchService } from '../branches/branch.service';

function today(): string {
  return localDateKey();
}

function balanceOf(invoice: SalesInvoice): number {
  return invoice.amount - invoice.amountPaid;
}

interface AllocationRow {
  invoice: SalesInvoice;
  selected: boolean;
  amount: number;
}

@Component({
  selector: 'his-billing-customer-payment-list-page',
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

      <div class="cpay-page">
        <header class="cpay-page__header">
          <div>
            <h1>{{ 'customerPayments.title' | translate }}</h1>
            <p class="cpay-page__subtitle">{{ 'customerPayments.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'customerPayments.recordPayment' | translate" icon="pi pi-plus" [disabled]="selectedCustomerId() === null" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-card [header]="'customerPayments.contextTitle' | translate">
          <p class="cpay-page__subtitle">{{ 'customerPayments.contextHint' | translate }}</p>
          <div class="cpay-page__form">
            <div class="cpay-page__row">
              <label class="cpay-page__field">
                {{ 'common.customer' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="customers()" optionLabel="code" optionValue="id" [placeholder]="'customerPayments.selectCustomer' | translate" [ngModel]="selectedCustomerId()" (ngModelChange)="onCustomerChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="cpay-page__field">
                {{ 'customerPayments.fiscalYear' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'customerPayments.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
            <pf-dynamic-form [definition]="contextDefinition()" [form]="contextForm" />
          </div>
        </p-card>

        <p-dialog [header]="'customerPayments.recordPayment' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form (ngSubmit)="save()" class="cpay-page__form">

            @if (selectedCustomerId() !== null) {
              @if (allocationRows().length === 0) {
                <p class="cpay-page__no-invoices">{{ 'customerPayments.noInvoices' | translate }}</p>
              } @else {
                <table class="cpay-page__allocations">
                  <thead>
                    <tr>
                      <th></th>
                      <th>{{ 'customerPayments.invoice' | translate }}</th>
                      <th>{{ 'common.currency' | translate }}</th>
                      <th>{{ 'common.balance' | translate }}</th>
                      <th>{{ 'customerPayments.amountToApply' | translate }}</th>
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
              <p class="cpay-page__hint">{{ 'customerPayments.rateHint' | translate }}</p>
              <pf-dynamic-form [definition]="exchangeRateDefinition(currency)" [form]="paymentForm" />
            }
            <pf-dynamic-form [definition]="paymentReferenceDefinition()" [form]="paymentForm" />
            <p class="cpay-page__hint">{{ 'customerPayments.referenceUnique' | translate }}</p>
            @if (branches().length > 0) {
              <pf-dynamic-form [definition]="branchDefinition()" [form]="paymentForm" />
            }
            <pf-dynamic-form [definition]="cashRoundingDefinition()" [form]="paymentForm" />
            <p class="cpay-page__hint">{{ 'customerPayments.cashRoundingHint' | translate }}</p>
            <pf-dynamic-form [definition]="paymentDescriptionDefinition()" [form]="paymentForm" />
            <div class="cpay-page__form-actions">
              <span class="cpay-page__total">{{ 'customerPayments.totalLabel' | translate: { total: (selectedTotal() | number: '1.2-2') } }}</span>
              <p-button type="submit" [loading]="recording()" [disabled]="!paymentFormState.valid() || !contextFormState.valid() || selectedTotal() === 0" [label]="'customerPayments.recordPayment' | translate" />
            </div>
          </form>
        </p-dialog>

        @if (selectedCustomerId() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'customerPayments.advance.title' | translate" icon="pi pi-plus" (onClick)="saveAdvanceDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'customerPayments.advance.title' | translate" [modal]="true" [(visible)]="saveAdvanceDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">{{ 'customerPayments.advance.subtitle' | translate }}</p>
            <form (ngSubmit)="saveAdvance()" class="cpay-page__form">
              @if (activeCompanies().length > 0) {
                <pf-dynamic-form [definition]="advanceCompanyDefinition()" [form]="advanceForm" />
              }
              <pf-dynamic-form [definition]="advanceDefinition()" [form]="advanceForm" />
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recordingAdvance()" [disabled]="!advanceFormState.valid() || !contextFormState.valid()" [label]="'customerPayments.advance.record' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        }

        @if (creditPayments().length > 0) {
          <div class="billing-actions-row">
            <p-button [label]="'customerPayments.applyCredit.title' | translate" icon="pi pi-plus" (onClick)="saveCreditDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'customerPayments.applyCredit.title' | translate" [modal]="true" [(visible)]="saveCreditDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">{{ 'customerPayments.applyCredit.subtitle' | translate }}</p>
            <form (ngSubmit)="saveCredit()" class="cpay-page__form">
              <pf-dynamic-form [definition]="creditDefinition()" [form]="creditForm" />
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="applyingCredit()" [disabled]="!creditFormState.valid()" [label]="'customerPayments.applyCredit.apply' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <div class="billing-actions-row">
            <p-button [label]="'customerPayments.refund.title' | translate" icon="pi pi-plus" (onClick)="saveRefundDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'customerPayments.refund.title' | translate" [modal]="true" [(visible)]="saveRefundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">{{ 'customerPayments.refund.subtitle' | translate }}</p>
            <form (ngSubmit)="saveRefund()" class="cpay-page__form">
              <pf-dynamic-form [definition]="refundDefinition()" [form]="refundForm" />
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="refundingCredit()" [disabled]="!refundFormState.valid()" [label]="'customerPayments.refund.title' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        }

        <gl-data-table
          [items]="payments()"
          [columns]="paymentColumns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'customerPayments.payments' | translate"
          [rowActions]="paymentRowActions()"
        >
          <ng-template glCell="customer" let-payment>{{ payment.customerCode }} -- {{ payment.customerName }}</ng-template>
          <ng-template glCell="invoices" let-payment>
            {{ invoiceListLabel(payment) || (payment.unappliedAmount > 0 ? ('customerPayments.onAccount' | translate) : '') }}
          </ng-template>
          <ng-template glCell="amount" let-payment>
            {{ payment.amount | number: '1.2-2' }} {{ payment.currencyCode ?? baseCurrencyCode() }}
            @if (payment.realizedExchangeDifference !== 0) {
              <span class="cpay-page__on-account">{{ (payment.realizedExchangeDifference > 0 ? 'customerPayments.fxGain' : 'customerPayments.fxLoss') | translate: { amount: ((payment.realizedExchangeDifference < 0 ? -payment.realizedExchangeDifference : payment.realizedExchangeDifference) | number: '1.2-2'), currency: baseCurrencyCode() } }}</span>
            }
            @if (payment.unappliedAmount > 0) {
              <span class="cpay-page__on-account">{{ 'customerPayments.onAccountAmount' | translate: { amount: (payment.unappliedAmount | number: '1.2-2') } }}</span>
            }
          </ng-template>
          <ng-template glCell="status" let-payment>
            <p-tag [severity]="statusSeverity(payment.status)" [value]="('customerPayments.status.' + payment.status) | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './customer-payment-list.page.scss',
})
export class CustomerPaymentListPage {
  private readonly customerPaymentService = inject(CustomerPaymentService);
  private readonly currencyService = inject(CurrencyService);
  private readonly companyService = inject(CompanyService);
  private readonly customerService = inject(CustomerService);
  private readonly salesInvoiceService = inject(SalesInvoiceService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly saveAdvanceDialogOpen = signal(false);
  protected readonly saveCreditDialogOpen = signal(false);
  protected readonly saveRefundDialogOpen = signal(false);
  protected readonly payments = signal<CustomerPayment[]>([]);
  protected readonly customers = signal<Customer[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedCustomerId = signal<string | null>(null);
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

  protected readonly contextForm = buildFormGroup({ id: 'customer-payment-context', fields: CustomerPaymentListPage.CONTEXT_FIELDS });
  protected readonly contextFormState = trackFormInstanceState(this.contextForm);

  protected readonly contextDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'customer-payment-context',
      fields: [
        { ...CustomerPaymentListPage.CONTEXT_FIELDS[0], label: this.translate.instant('customerPayments.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('customerPayments.selectPeriod') } },
        { ...CustomerPaymentListPage.CONTEXT_FIELDS[1], label: this.translate.instant('customerPayments.cashAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('customerPayments.selectAccount') } },
      ],
    };
  });

  private static readonly PAYMENT_DATE_FIELD: FieldDefinition = { key: 'paymentDate', fieldType: 'date', required: true };
  private static readonly EXCHANGE_RATE_FIELD: FieldDefinition = { key: 'exchangeRate', fieldType: 'number' };
  private static readonly PAYMENT_REFERENCE_FIELD: FieldDefinition = { key: 'paymentReference', fieldType: 'text', props: { maxLength: 64 } };
  private static readonly BRANCH_FIELD: FieldDefinition = { key: 'branchId', fieldType: 'select' };
  private static readonly APPLY_CASH_ROUNDING_FIELD: FieldDefinition = { key: 'applyCashRounding', fieldType: 'checkbox' };
  private static readonly PAYMENT_DESCRIPTION_FIELD: FieldDefinition = { key: 'description', fieldType: 'text' };

  protected readonly paymentForm = buildFormGroup(
    {
      id: 'customer-payment',
      fields: [
        CustomerPaymentListPage.PAYMENT_DATE_FIELD,
        CustomerPaymentListPage.EXCHANGE_RATE_FIELD,
        CustomerPaymentListPage.PAYMENT_REFERENCE_FIELD,
        CustomerPaymentListPage.BRANCH_FIELD,
        CustomerPaymentListPage.APPLY_CASH_ROUNDING_FIELD,
        CustomerPaymentListPage.PAYMENT_DESCRIPTION_FIELD,
      ],
    },
    { paymentDate: today(), applyCashRounding: false },
  );
  protected readonly paymentFormState = trackFormInstanceState(this.paymentForm);

  protected readonly paymentDateDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'customer-payment-date', fields: [{ ...CustomerPaymentListPage.PAYMENT_DATE_FIELD, label: this.translate.instant('customerPayments.paymentDate') }] };
  });

  protected exchangeRateDefinition(currency: string): FormDefinition {
    this.translate.currentLang();
    return {
      id: 'customer-payment-exchange-rate',
      fields: [{ ...CustomerPaymentListPage.EXCHANGE_RATE_FIELD, label: this.translate.instant('customerPayments.exchangeRateFor', { from: currency, to: this.baseCurrencyCode() }), props: { placeholder: this.translate.instant('customerPayments.recordedRate') } }],
    };
  }

  protected readonly paymentReferenceDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'customer-payment-reference', fields: [{ ...CustomerPaymentListPage.PAYMENT_REFERENCE_FIELD, label: this.translate.instant('customerPayments.referenceHint') }] };
  });

  protected readonly branchDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'customer-payment-branch',
      fields: [{ ...CustomerPaymentListPage.BRANCH_FIELD, label: this.translate.instant('common.branch'), props: { options: this.branchOptions(), showClear: true, placeholder: this.translate.instant('customerPayments.noBranch') } }],
    };
  });

  protected readonly cashRoundingDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'customer-payment-cash-rounding', fields: [{ ...CustomerPaymentListPage.APPLY_CASH_ROUNDING_FIELD, label: this.translate.instant('customerPayments.cashRounding') }] };
  });

  protected readonly paymentDescriptionDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'customer-payment-description', fields: [{ ...CustomerPaymentListPage.PAYMENT_DESCRIPTION_FIELD, label: this.translate.instant('common.description') }] };
  });

  protected readonly recordingAdvance = signal(false);

  private static readonly ADVANCE_COMPANY_FIELD: FieldDefinition = { key: 'companyId', fieldType: 'select' };
  private static readonly ADVANCE_FIELDS: readonly FieldDefinition[] = [
    { key: 'advanceAccountId', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'paymentReference', fieldType: 'text', props: { maxLength: 64 } },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly advanceForm = buildFormGroup({ id: 'customer-payment-advance', fields: [CustomerPaymentListPage.ADVANCE_COMPANY_FIELD, ...CustomerPaymentListPage.ADVANCE_FIELDS] });
  protected readonly advanceFormState = trackFormInstanceState(this.advanceForm);

  protected readonly advanceCompanyDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'customer-payment-advance-company',
      fields: [{ ...CustomerPaymentListPage.ADVANCE_COMPANY_FIELD, label: this.translate.instant('customerPayments.company'), props: { options: this.activeCompanyOptions(), showClear: true, placeholder: this.translate.instant('customerPayments.noCompany') } }],
    };
  });

  protected readonly advanceDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'customer-payment-advance',
      fields: [
        { ...CustomerPaymentListPage.ADVANCE_FIELDS[0], label: this.translate.instant('customerPayments.advanceAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('customerPayments.selectAccount') } },
        { ...CustomerPaymentListPage.ADVANCE_FIELDS[1], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
        { ...CustomerPaymentListPage.ADVANCE_FIELDS[2], label: this.translate.instant('customerPayments.referenceHint') },
        { ...CustomerPaymentListPage.ADVANCE_FIELDS[3], label: this.translate.instant('common.description') },
      ],
    };
  });

  protected readonly applyingCredit = signal(false);
  protected readonly eligibleInvoices = computed(() => this.allocationRows().map((r) => r.invoice));
  protected readonly creditPayments = computed(() =>
    this.payments().filter((p) => p.customerId === this.selectedCustomerId() && p.status === 'Posted' && p.remainingCredit > 0),
  );

  private static readonly CREDIT_FIELDS: readonly FieldDefinition[] = [
    { key: 'sourcePaymentId', fieldType: 'select', required: true },
    { key: 'salesInvoiceId', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
  ];

  protected readonly creditForm = buildFormGroup({ id: 'customer-payment-credit', fields: CustomerPaymentListPage.CREDIT_FIELDS });
  protected readonly creditFormState = trackFormInstanceState(this.creditForm);

  protected readonly creditDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'customer-payment-credit',
      fields: [
        { ...CustomerPaymentListPage.CREDIT_FIELDS[0], label: this.translate.instant('customerPayments.sourceAdvance'), props: { options: this.creditPaymentOptions(), placeholder: this.translate.instant('customerPayments.selectAdvance') } },
        { ...CustomerPaymentListPage.CREDIT_FIELDS[1], label: this.translate.instant('customerPayments.invoice'), props: { options: this.eligibleInvoiceOptions(), placeholder: this.translate.instant('customerPayments.selectInvoice') } },
        { ...CustomerPaymentListPage.CREDIT_FIELDS[2], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
      ],
    };
  });

  protected readonly refundingCredit = signal(false);

  private static readonly REFUND_FIELDS: readonly FieldDefinition[] = [
    { key: 'sourcePaymentId', fieldType: 'select', required: true },
    { key: 'cashAccountId', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
  ];

  protected readonly refundForm = buildFormGroup({ id: 'customer-payment-refund', fields: CustomerPaymentListPage.REFUND_FIELDS });
  protected readonly refundFormState = trackFormInstanceState(this.refundForm);

  protected readonly refundDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'customer-payment-refund',
      fields: [
        { ...CustomerPaymentListPage.REFUND_FIELDS[0], label: this.translate.instant('customerPayments.sourceAdvance'), props: { options: this.creditPaymentOptions(), placeholder: this.translate.instant('customerPayments.selectAdvance') } },
        { ...CustomerPaymentListPage.REFUND_FIELDS[1], label: this.translate.instant('customerPayments.cashAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('customerPayments.selectAccount') } },
        { ...CustomerPaymentListPage.REFUND_FIELDS[2], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    inject(BranchService).list().subscribe((branches) => this.branches.set(branches));
    this.loadPayments();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.customerService.list(false).subscribe((customers) => this.customers.set(customers));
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

  protected readonly paymentColumns = computed<DataTableColumn<CustomerPayment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('customerPayments.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'reference', header: this.translate.instant('common.reference'), cell: (row) => row.paymentReference ?? '—' },
      { key: 'customer', header: this.translate.instant('common.customer'), exportable: false },
      { key: 'company', header: this.translate.instant('customerPayments.company'), cell: (row) => this.companyCode(row.companyId) },
      { key: 'invoices', header: this.translate.instant('customerPayments.invoices'), exportable: false },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.paymentDate },
      { key: 'amount', header: this.translate.instant('common.amount'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly paymentRowActions = computed<DataTableRowAction<CustomerPayment>[]>(() => {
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

  protected invoiceListLabel(payment: CustomerPayment): string {
    return payment.allocations.map((a) => a.salesInvoiceNumber).join(', ');
  }

  protected creditPaymentLabel(payment: CustomerPayment | undefined): string {
    return payment ? this.translate.instant('customerPayments.creditOption', { number: payment.number, remaining: payment.remainingCredit.toFixed(2) }) : '';
  }

  protected statusSeverity(status: CustomerPayment['status']): 'success' | 'danger' {
    return status === 'Cancelled' ? 'danger' : 'success';
  }

  protected async cancel(payment: CustomerPayment): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('customerPayments.cancelTitle'),
      message:
        payment.allocations.length === 1
          ? this.translate.instant('customerPayments.cancelMessageOne', { number: payment.number })
          : this.translate.instant('customerPayments.cancelMessageMany', { number: payment.number, count: payment.allocations.length }),
      confirmLabel: this.translate.instant('customerPayments.cancelConfirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.customerPaymentService
      .cancel(
        payment.id,
        { fiscalPeriodId: payment.fiscalPeriodId, entryDate: today(), description: `Reversal of ${payment.number}` },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('customerPayments.cancelled'));
          this.loadPayments();
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('customerPayments.cancelFailed')),
      });
  }

  protected onCustomerChange(customerId: string | null): void {
    this.selectedCustomerId.set(customerId);
    this.allocationRows.set([]);

    if (customerId === null) {
      return;
    }

    this.salesInvoiceService.list(customerId).subscribe((invoices) => {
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
    const customerId = this.selectedCustomerId();
    const selected = this.allocationRows().filter((r) => r.selected && r.amount > 0);

    if (this.contextForm.invalid || this.paymentForm.invalid || customerId === null || selected.length === 0) {
      return;
    }

    const context = this.contextForm.getRawValue();
    const value = this.paymentForm.getRawValue();

    if (context.fiscalPeriodId === null || context.cashAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.customerPaymentService
      .record(
        {
          customerId,
          fiscalPeriodId: context.fiscalPeriodId,
          paymentDate: value.paymentDate,
          cashAccountId: context.cashAccountId,
          description: value.description || null,
          allocations: selected.map((r) => ({ salesInvoiceId: r.invoice.id, amount: r.amount })),
          paymentReference: value.paymentReference || null,
          exchangeRate: value.exchangeRate ? Number(value.exchangeRate) : null,
          branchId: value.branchId,
          applyCashRounding: value.applyCashRounding,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success(this.translate.instant('customerPayments.recorded'));
          this.paymentForm.patchValue({ description: '', paymentReference: '', exchangeRate: null, applyCashRounding: false });
          this.recording.set(false);
          this.loadPayments();
          this.onCustomerChange(customerId);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('customerPayments.recordFailed'));
          this.recording.set(false);
        },
      });
  }

  protected saveAdvance(): void {
    const customerId = this.selectedCustomerId();
    const fiscalPeriodId = this.contextForm.getRawValue().fiscalPeriodId;
    const cashAccountId = this.contextForm.getRawValue().cashAccountId;

    if (this.advanceForm.invalid || customerId === null || fiscalPeriodId === null || cashAccountId === null) {
      return;
    }

    const value = this.advanceForm.getRawValue();

    if (value.advanceAccountId === null || value.amount === null) {
      return;
    }

    this.recordingAdvance.set(true);

    this.customerPaymentService
      .recordAdvance(
        {
          customerId,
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
          this.toastService.success(this.translate.instant('customerPayments.advance.recorded'));
          this.advanceForm.reset({ advanceAccountId: null, amount: null, paymentReference: '', description: '', companyId: null });
          this.recordingAdvance.set(false);
          this.loadPayments();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('customerPayments.advance.recordFailed'));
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

    if (value.sourcePaymentId === null || value.salesInvoiceId === null || value.amount === null) {
      return;
    }

    this.applyingCredit.set(true);

    this.customerPaymentService
      .applyCredit(
        value.sourcePaymentId,
        { salesInvoiceId: value.salesInvoiceId, amount: value.amount, fiscalPeriodId, entryDate: today(), description: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveCreditDialogOpen.set(false);
          this.toastService.success(this.translate.instant('customerPayments.applyCredit.applied'));
          this.creditForm.reset({ sourcePaymentId: null, salesInvoiceId: null, amount: null });
          this.applyingCredit.set(false);
          this.loadPayments();

          const customerId = this.selectedCustomerId();
          if (customerId !== null) {
            this.onCustomerChange(customerId);
          }
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('customerPayments.applyCredit.applyFailed'));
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

    this.customerPaymentService
      .refundCredit(
        value.sourcePaymentId,
        { amount: value.amount, cashAccountId: value.cashAccountId, fiscalPeriodId, entryDate: today(), description: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveRefundDialogOpen.set(false);
          this.toastService.success(this.translate.instant('customerPayments.refund.refunded'));
          this.refundForm.reset({ sourcePaymentId: null, cashAccountId: null, amount: null });
          this.refundingCredit.set(false);
          this.loadPayments();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('customerPayments.refund.refundFailed'));
          this.refundingCredit.set(false);
        },
      });
  }

  private loadPayments(): void {
    this.customerPaymentService.list().subscribe((payments) => this.payments.set(payments));
  }
}
