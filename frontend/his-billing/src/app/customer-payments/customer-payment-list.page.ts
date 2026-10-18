import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  return new Date().toISOString().slice(0, 10);
}

function balanceOf(invoice: SalesInvoice): number {
  return invoice.amount - invoice.amountPaid;
}

function invoicePlural(count: number): string {
  return count === 1 ? 'the invoice' : `all ${count} invoices`;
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
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cpay-page">
        <header class="cpay-page__header">
          <div>
            <h1>Customer Payments</h1>
            <p class="cpay-page__subtitle">Pick a customer, then check off one or more of their Posted/PartiallyPaid invoices to settle in a single payment. Each allocation's amount defaults to that invoice's remaining balance but can be reduced for a partial payment. Recording posts one Journal Entry (Dr Cash, Cr Receivable per invoice) immediately -- there is no separate draft/post step.</p>
          </div>
          <p-button label="Record Payment" icon="pi pi-plus" [disabled]="selectedCustomerId() === null" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-card header="Customer, fiscal period and cash account">
          <p class="cpay-page__subtitle">Choose these first -- every payment, advance, credit application and refund below is recorded for this customer in this period against this account.</p>
          <div [formGroup]="form" class="cpay-page__form">
            <div class="cpay-page__row">
              <label class="cpay-page__field">
                Customer <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="customers()" optionLabel="code" optionValue="id" placeholder="Select customer..." [ngModel]="selectedCustomerId()" (ngModelChange)="onCustomerChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="cpay-page__field">
                Fiscal Year <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" placeholder="Select fiscal year..." [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="cpay-page__field">
                Fiscal Period <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." />
              </label>
              <label class="cpay-page__field">
                Cash / Bank Account <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" placeholder="Select account...">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
          </div>
        </p-card>

        <p-dialog header="Record Payment" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="cpay-page__form">
            @if (selectedCustomerId() !== null) {
              @if (allocationRows().length === 0) {
                <p class="cpay-page__no-invoices">This customer has no Posted/PartiallyPaid invoices to pay.</p>
              } @else {
                <table class="cpay-page__allocations">
                  <thead>
                    <tr>
                      <th></th>
                      <th>Invoice</th>
                      <th>Currency</th>
                      <th>Balance</th>
                      <th>Amount to Apply</th>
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
                Payment Date <span class="cpay-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="paymentDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            @if (foreignCurrency(); as currency) {
              <label class="cpay-page__field">
                Exchange Rate ({{ currency }} to {{ baseCurrencyCode() }})
                <input pInputText type="number" min="0" step="any" formControlName="exchangeRate" placeholder="(recorded rate on the payment date)" />
                <span class="cpay-page__hint">Each invoice is cleared at the rate it was booked at; the difference against this rate posts as realized exchange gain or loss.</span>
              </label>
            }
            <label class="cpay-page__field">
              Reference (bank/wire ref. or cheque no.)
              <input pInputText formControlName="paymentReference" maxlength="64" />
              <span class="cpay-page__hint">The same reference cannot be recorded twice for this customer.</span>
            </label>
            @if (branches().length > 0) {
              <label class="cpay-page__field">
                Branch
                <p-select formControlName="branchId" [options]="branches()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="(no branch)" />
              </label>
            }
            <label class="cpay-page__field">
              <span><p-checkbox formControlName="applyCashRounding" [binary]="true" inputId="cpay-cash-rounding" /> Cash rounding</span>
              <span class="cpay-page__hint">Cash counted in the smallest coin: an invoice within a coin of its balance is settled in full, the difference written off.</span>
            </label>
            <label class="cpay-page__field">
              Description
              <input pInputText formControlName="description" />
            </label>
            <div class="cpay-page__form-actions">
              <span class="cpay-page__total">Total: {{ selectedTotal() | number: '1.2-2' }}</span>
              <p-button type="submit" [loading]="recording()" [disabled]="form.invalid || selectedTotal() === 0" label="Record Payment" />
            </div>
          </form>
        </p-dialog>

        @if (selectedCustomerId() !== null) {
          <div class="billing-actions-row">
            <p-button label="Record an Advance (On Account)" icon="pi pi-plus" (onClick)="saveAdvanceDialogOpen.set(true)" />
          </div>
          <p-dialog header="Record an Advance (On Account)" [modal]="true" [(visible)]="saveAdvanceDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">A deposit or prepayment from this customer with no invoice to apply it to yet -- posts Dr Cash, Cr the account below. Uses the customer/period/cash account selected above. Its remaining credit can later be applied to an invoice or refunded back as cash, below.</p>
            <form [formGroup]="advanceForm" (ngSubmit)="saveAdvance()" class="cpay-page__form">
              <div class="cpay-page__row">
                @if (activeCompanies().length > 0) {
                  <label class="cpay-page__field">
                    Company
                    <p-select formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="(no company)" />
                  </label>
                }
                <label class="cpay-page__field">
                  Advance / On-Account Account <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="advanceAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" placeholder="Select account...">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  Amount <span class="cpay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <label class="cpay-page__field">
                Reference (bank/wire ref. or cheque no.)
                <input pInputText formControlName="paymentReference" maxlength="64" />
              </label>
              <label class="cpay-page__field">
                Description
                <input pInputText formControlName="description" />
              </label>
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recordingAdvance()" [disabled]="advanceForm.invalid || form.get('fiscalPeriodId')!.invalid || form.get('cashAccountId')!.invalid" label="Record Advance" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        }

        @if (creditPayments().length > 0) {
          <div class="billing-actions-row">
            <p-button label="Apply Existing Credit" icon="pi pi-plus" (onClick)="saveCreditDialogOpen.set(true)" />
          </div>
          <p-dialog header="Apply Existing Credit" [modal]="true" [(visible)]="saveCreditDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">Draw down this customer's remaining "on account" credit against one of their invoices below. Posts its own Journal Entry (Dr the advance's account, Cr the invoice's receivable account) -- the advance's own original entry is untouched.</p>
            <form [formGroup]="creditForm" (ngSubmit)="saveCredit()" class="cpay-page__form">
              <div class="cpay-page__row">
                <label class="cpay-page__field">
                  Source Advance <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourcePaymentId" [options]="creditPayments()" optionLabel="number" optionValue="id" placeholder="Select advance...">
                    <ng-template #selectedItem let-selected>{{ creditPaymentLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditPaymentLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  Invoice <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="salesInvoiceId" [options]="eligibleInvoices()" optionLabel="number" optionValue="id" placeholder="Select invoice..." />
                </label>
                <label class="cpay-page__field">
                  Amount <span class="cpay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="applyingCredit()" [disabled]="creditForm.invalid" label="Apply Credit" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <div class="billing-actions-row">
            <p-button label="Refund Credit" icon="pi pi-plus" (onClick)="saveRefundDialogOpen.set(true)" />
          </div>
          <p-dialog header="Refund Credit" [modal]="true" [(visible)]="saveRefundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cpay-page__subtitle">Pay this customer's remaining "on account" credit back out as cash instead of ever applying it to an invoice. Posts its own Journal Entry (Dr the advance's account, Cr the cash account below) -- the advance's own original entry is untouched.</p>
            <form [formGroup]="refundForm" (ngSubmit)="saveRefund()" class="cpay-page__form">
              <div class="cpay-page__row">
                <label class="cpay-page__field">
                  Source Advance <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourcePaymentId" [options]="creditPayments()" optionLabel="number" optionValue="id" placeholder="Select advance...">
                    <ng-template #selectedItem let-selected>{{ creditPaymentLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditPaymentLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  Cash / Bank Account <span class="cpay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" placeholder="Select account...">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="cpay-page__field">
                  Amount <span class="cpay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="cpay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="refundingCredit()" [disabled]="refundForm.invalid" label="Refund Credit" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        }

        <p-card header="Payments">
          @if (payments().length === 0) {
            <div class="cpay-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No payments recorded yet</p>
              <p class="billing-empty__subtitle">Record one using the button above.</p>
            </div>
          } @else {
            <p-table [value]="payments()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Reference</th>
                  <th>Customer</th>
                  <th>Company</th>
                  <th>Invoices</th>
                  <th>Date</th>
                  <th>Amount</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-payment>
                <tr>
                  <td class="cpay-page__number">{{ payment.number }}</td>
                  <td>{{ payment.paymentReference ?? '—' }}</td>
                  <td>{{ payment.customerCode }} -- {{ payment.customerName }}</td>
                  <td>{{ companyCode(payment.companyId) }}</td>
                  <td>{{ invoiceListLabel(payment) || (payment.unappliedAmount > 0 ? 'On account' : '') }}</td>
                  <td>{{ payment.paymentDate }}</td>
                  <td>
                    {{ payment.amount | number: '1.2-2' }} {{ payment.currencyCode ?? baseCurrencyCode() }}
                    @if (payment.realizedExchangeDifference !== 0) {
                      <span class="cpay-page__on-account">(FX {{ payment.realizedExchangeDifference > 0 ? 'gain' : 'loss' }} {{ (payment.realizedExchangeDifference < 0 ? -payment.realizedExchangeDifference : payment.realizedExchangeDifference) | number: '1.2-2' }} {{ baseCurrencyCode() }})</span>
                    }
                    @if (payment.unappliedAmount > 0) {
                      <span class="cpay-page__on-account">({{ payment.unappliedAmount | number: '1.2-2' }} on account)</span>
                    }
                  </td>
                  <td><p-tag [severity]="statusSeverity(payment.status)" [value]="payment.status" /></td>
                  <td>
                    @if (payment.status === 'Posted') {
                      <p-button severity="danger" [text]="true" label="Cancel" (onClick)="cancel(payment)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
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

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected invoiceListLabel(payment: CustomerPayment): string {
    return payment.allocations.map((a) => a.salesInvoiceNumber).join(', ');
  }

  protected creditPaymentLabel(payment: CustomerPayment | undefined): string {
    return payment ? `${payment.number} (${payment.remainingCredit.toFixed(2)} remaining)` : '';
  }

  protected statusSeverity(status: CustomerPayment['status']): 'success' | 'danger' {
    return status === 'Cancelled' ? 'danger' : 'success';
  }

  protected async cancel(payment: CustomerPayment): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Cancel payment',
      message: `Cancel "${payment.number}"? This reverses its journal entry and rolls back the paid amount on ${invoicePlural(payment.allocations.length)} it settled. This does not refund the customer -- it only corrects a recording mistake.`,
      confirmLabel: 'Cancel Payment',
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
          this.toastService.success('Payment cancelled.');
          this.loadPayments();
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to cancel payment.'),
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
          this.toastService.success('Payment recorded.');
          this.form.patchValue({ description: '', paymentReference: '', exchangeRate: null, applyCashRounding: false });
          this.recording.set(false);
          this.loadPayments();
          this.onCustomerChange(customerId);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to record payment.');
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
          this.toastService.success('Advance recorded.');
          this.advanceForm.reset({ advanceAccountId: null, amount: null, paymentReference: '', description: '', companyId: null });
          this.recordingAdvance.set(false);
          this.loadPayments();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to record advance.');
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
          this.toastService.success('Credit applied.');
          this.creditForm.reset({ sourcePaymentId: null, salesInvoiceId: null, amount: null });
          this.applyingCredit.set(false);
          this.loadPayments();

          const customerId = this.selectedCustomerId();
          if (customerId !== null) {
            this.onCustomerChange(customerId);
          }
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to apply credit.');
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
          this.toastService.success('Credit refunded.');
          this.refundForm.reset({ sourcePaymentId: null, cashAccountId: null, amount: null });
          this.refundingCredit.set(false);
          this.loadPayments();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to refund credit.');
          this.refundingCredit.set(false);
        },
      });
  }

  private loadPayments(): void {
    this.customerPaymentService.list().subscribe((payments) => this.payments.set(payments));
  }
}
