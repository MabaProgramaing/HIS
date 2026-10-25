import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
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

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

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
    FormsModule,
    ReactiveFormsModule,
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
          <div [formGroup]="form" class="cpay-page__form">
            <div class="cpay-page__row">
              <label class="cpay-page__field">
                {{ 'common.customer' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="customers()" optionLabel="code" optionValue="id" [placeholder]="'customerPayments.selectCustomer' | translate" [ngModel]="selectedCustomerId()" (ngModelChange)="onCustomerChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="cpay-page__field">
                {{ 'customerPayments.fiscalYear' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'customerPayments.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="cpay-page__field">
                {{ 'customerPayments.fiscalPeriod' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'customerPayments.selectPeriod' | translate" />
              </label>
              <label class="cpay-page__field">
                {{ 'customerPayments.cashAccount' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'customerPayments.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
          </div>
        </p-card>

        <p-dialog [header]="'customerPayments.recordPayment' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="cpay-page__form">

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

            <div class="cpay-page__row">
              <label class="cpay-page__field">
                {{ 'customerPayments.paymentDate' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="paymentDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            @if (foreignCurrency(); as currency) {
              <label class="cpay-page__field">
                {{ 'customerPayments.exchangeRateFor' | translate: { from: currency, to: baseCurrencyCode() } }}
                <input pInputText type="number" min="0" step="any" formControlName="exchangeRate" [placeholder]="'customerPayments.recordedRate' | translate" />
                <span class="cpay-page__hint">{{ 'customerPayments.rateHint' | translate }}</span>
              </label>
            }
            <label class="cpay-page__field">
              {{ 'customerPayments.referenceHint' | translate }}
              <input pInputText formControlName="paymentReference" maxlength="64" />
              <span class="cpay-page__hint">{{ 'customerPayments.referenceUnique' | translate }}</span>
            </label>
            @if (branches().length > 0) {
              <label class="cpay-page__field">
                {{ 'common.branch' | translate }}
                <p-select formControlName="branchId" [options]="branches()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'customerPayments.noBranch' | translate" />
              </label>
            }
            <label class="cpay-page__field">
              <span><p-checkbox formControlName="applyCashRounding" [binary]="true" inputId="cpay-cash-rounding" /> {{ 'customerPayments.cashRounding' | translate }}</span>
              <span class="cpay-page__hint">{{ 'customerPayments.cashRoundingHint' | translate }}</span>
            </label>
            <label class="cpay-page__field">
              {{ 'common.description' | translate }}
              <input pInputText formControlName="description" />
            </label>
            <div class="cpay-page__form-actions">
              <span class="cpay-page__total">{{ 'customerPayments.totalLabel' | translate: { total: (selectedTotal() | number: '1.2-2') } }}</span>
              <p-button type="submit" [loading]="recording()" [disabled]="form.invalid || selectedTotal() === 0" [label]="'customerPayments.recordPayment' | translate" />
            </div>
          </form>
        </p-dialog>

        @if (selectedCustomerId() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'customerPayments.advance.title' | translate" icon="pi pi-plus" (onClick)="saveAdvanceDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'customerPayments.advance.title' | translate" [modal]="true" [(visible)]="saveAdvanceDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">{{ 'customerPayments.advance.subtitle' | translate }}</p>
            <form [formGroup]="advanceForm" (ngSubmit)="saveAdvance()" class="cpay-page__form">
              <div class="cpay-page__row">
                @if (activeCompanies().length > 0) {
                  <label class="cpay-page__field">
                    {{ 'customerPayments.company' | translate }}
                    <p-select formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'customerPayments.noCompany' | translate" />
                  </label>
                }
                <label class="cpay-page__field">
                  {{ 'customerPayments.advanceAccount' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="advanceAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'customerPayments.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  {{ 'common.amount' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <label class="cpay-page__field">
                {{ 'customerPayments.referenceHint' | translate }}
                <input pInputText formControlName="paymentReference" maxlength="64" />
              </label>
              <label class="cpay-page__field">
                {{ 'common.description' | translate }}
                <input pInputText formControlName="description" />
              </label>
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recordingAdvance()" [disabled]="advanceForm.invalid || form.get('fiscalPeriodId')!.invalid || form.get('cashAccountId')!.invalid" [label]="'customerPayments.advance.record' | translate" severity="secondary" />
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
            <form [formGroup]="creditForm" (ngSubmit)="saveCredit()" class="cpay-page__form">
              <div class="cpay-page__row">
                <label class="cpay-page__field">
                  {{ 'customerPayments.sourceAdvance' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourcePaymentId" [options]="creditPayments()" optionLabel="number" optionValue="id" [placeholder]="'customerPayments.selectAdvance' | translate">
                    <ng-template #selectedItem let-selected>{{ creditPaymentLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditPaymentLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  {{ 'customerPayments.invoice' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="salesInvoiceId" [options]="eligibleInvoices()" optionLabel="number" optionValue="id" [placeholder]="'customerPayments.selectInvoice' | translate" />
                </label>
                <label class="cpay-page__field">
                  {{ 'common.amount' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="applyingCredit()" [disabled]="creditForm.invalid" [label]="'customerPayments.applyCredit.apply' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <div class="billing-actions-row">
            <p-button [label]="'customerPayments.refund.title' | translate" icon="pi pi-plus" (onClick)="saveRefundDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'customerPayments.refund.title' | translate" [modal]="true" [(visible)]="saveRefundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">{{ 'customerPayments.refund.subtitle' | translate }}</p>
            <form [formGroup]="refundForm" (ngSubmit)="saveRefund()" class="cpay-page__form">
              <div class="cpay-page__row">
                <label class="cpay-page__field">
                  {{ 'customerPayments.sourceAdvance' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourcePaymentId" [options]="creditPayments()" optionLabel="number" optionValue="id" [placeholder]="'customerPayments.selectAdvance' | translate">
                    <ng-template #selectedItem let-selected>{{ creditPaymentLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditPaymentLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  {{ 'customerPayments.cashAccount' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'customerPayments.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  {{ 'common.amount' | translate }} <span class="cpay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="refundingCredit()" [disabled]="refundForm.invalid" [label]="'customerPayments.refund.title' | translate" severity="secondary" />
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
  private readonly formBuilder = inject(FormBuilder);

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

  protected readonly form = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    paymentDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    cashAccountId: [null as string | null, Validators.required],
    exchangeRate: [null as number | null],
    branchId: [null as string | null],
    paymentReference: [''],
    applyCashRounding: [false],
    description: [''],
  });

  protected readonly recordingAdvance = signal(false);

  protected readonly advanceForm = this.formBuilder.nonNullable.group({
    advanceAccountId: [null as string | null, Validators.required],
    companyId: [null as string | null],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    paymentReference: [''],
    description: [''],
  });

  protected readonly applyingCredit = signal(false);
  protected readonly eligibleInvoices = computed(() => this.allocationRows().map((r) => r.invoice));
  protected readonly creditPayments = computed(() =>
    this.payments().filter((p) => p.customerId === this.selectedCustomerId() && p.status === 'Posted' && p.remainingCredit > 0),
  );

  protected readonly creditForm = this.formBuilder.nonNullable.group({
    sourcePaymentId: [null as string | null, Validators.required],
    salesInvoiceId: [null as string | null, Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
  });

  protected readonly refundingCredit = signal(false);

  protected readonly refundForm = this.formBuilder.nonNullable.group({
    sourcePaymentId: [null as string | null, Validators.required],
    cashAccountId: [null as string | null, Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
  });

  constructor() {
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
    this.form.patchValue({ fiscalPeriodId: null });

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

    if (this.form.invalid || customerId === null || selected.length === 0) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.fiscalPeriodId === null || value.cashAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.customerPaymentService
      .record(
        {
          customerId,
          fiscalPeriodId: value.fiscalPeriodId,
          paymentDate: value.paymentDate,
          cashAccountId: value.cashAccountId,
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
          this.form.patchValue({ description: '', paymentReference: '', exchangeRate: null, applyCashRounding: false });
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
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;
    const cashAccountId = this.form.getRawValue().cashAccountId;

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
          paymentDate: this.form.getRawValue().paymentDate,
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
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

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
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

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
