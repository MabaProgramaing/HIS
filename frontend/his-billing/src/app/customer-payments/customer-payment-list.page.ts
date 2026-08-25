import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { SalesInvoice } from '../sales-invoices/sales-invoice.models';
import { SalesInvoiceService } from '../sales-invoices/sales-invoice.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CustomerPayment } from './customer-payment.models';
import { CustomerPaymentService } from './customer-payment.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

function balanceOf(invoice: SalesInvoice): number {
  return invoice.amount - invoice.amountPaid;
}

@Component({
  selector: 'his-billing-customer-payment-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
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
            <p class="cpay-page__subtitle">Recording a payment settles part or all of a Posted/PartiallyPaid invoice and posts its Journal Entry (Dr Cash, Cr Receivable) immediately -- there is no separate draft/post step. The amount defaults to the invoice's remaining balance but can be reduced for a partial payment.</p>
          </div>
        </header>

        <p-card header="Record Payment">
          <form [formGroup]="form" (ngSubmit)="save()" class="cpay-page__form">
            <div class="cpay-page__row">
              <label class="cpay-page__field">
                Invoice <span class="cpay-page__required" aria-hidden="true">*</span>
                <p-select [options]="unpaidInvoices()" optionLabel="number" optionValue="id" placeholder="Select invoice..." [ngModel]="selectedInvoiceId()" (ngModelChange)="onInvoiceChange($event)" [ngModelOptions]="{ standalone: true }">
                  <ng-template #selectedItem let-selected>{{ invoiceLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ invoiceLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="cpay-page__field">
                Amount <span class="cpay-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
              </label>
              <label class="cpay-page__field">
                Payment Date <span class="cpay-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="paymentDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <label class="cpay-page__field">
              Cash / Bank Account <span class="cpay-page__required" aria-hidden="true">*</span>
              <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" placeholder="Select account...">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>
            <label class="cpay-page__field">
              Description
              <input pInputText formControlName="description" />
            </label>
            <div class="cpay-page__form-actions">
              <p-button type="submit" [loading]="recording()" [disabled]="form.invalid || selectedInvoiceId() === null" label="Record Payment" />
            </div>
          </form>
        </p-card>

        <p-card header="Payments">
          @if (payments().length === 0) {
            <div class="cpay-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No payments recorded yet</p>
              <p class="billing-empty__subtitle">Record one using the form above.</p>
            </div>
          } @else {
            <p-table [value]="payments()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Customer</th>
                  <th>Invoice</th>
                  <th>Date</th>
                  <th>Amount</th>
                </tr>
              </ng-template>
              <ng-template #body let-payment>
                <tr>
                  <td class="cpay-page__number">{{ payment.number }}</td>
                  <td>{{ payment.customerCode }} -- {{ payment.customerName }}</td>
                  <td>{{ payment.salesInvoiceNumber }}</td>
                  <td>{{ payment.paymentDate }}</td>
                  <td>{{ payment.amount | number: '1.2-2' }}</td>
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
  private readonly salesInvoiceService = inject(SalesInvoiceService);
  private readonly accountService = inject(AccountService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly payments = signal<CustomerPayment[]>([]);
  protected readonly invoices = signal<SalesInvoice[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly recording = signal(false);
  protected readonly selectedInvoiceId = signal<string | null>(null);

  protected readonly unpaidInvoices = computed(() => this.invoices().filter((i) => i.status === 'Posted' || i.status === 'PartiallyPaid'));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));

  protected readonly form = this.formBuilder.nonNullable.group({
    amount: [0, [Validators.required, Validators.min(0.01)]],
    paymentDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    cashAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  constructor() {
    this.loadPayments();
    this.salesInvoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
  }

  protected invoiceLabel(invoice: SalesInvoice | undefined): string {
    return invoice ? `${invoice.number} -- ${invoice.customerCode} (balance ${balanceOf(invoice).toFixed(2)})` : '';
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected onInvoiceChange(invoiceId: string | null): void {
    this.selectedInvoiceId.set(invoiceId);

    const invoice = this.invoices().find((i) => i.id === invoiceId);
    this.form.patchValue({ amount: invoice ? balanceOf(invoice) : 0 });
  }

  protected save(): void {
    const invoiceId = this.selectedInvoiceId();

    if (this.form.invalid || invoiceId === null) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.cashAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.customerPaymentService
      .record(
        {
          salesInvoiceId: invoiceId,
          amount: value.amount,
          paymentDate: value.paymentDate,
          cashAccountId: value.cashAccountId,
          description: value.description || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Payment recorded.');
          this.form.reset({ amount: 0, paymentDate: today(), description: '' });
          this.selectedInvoiceId.set(null);
          this.recording.set(false);
          this.loadPayments();
          this.salesInvoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to record payment.');
          this.recording.set(false);
        },
      });
  }

  private loadPayments(): void {
    this.customerPaymentService.list().subscribe((payments) => this.payments.set(payments));
  }
}
