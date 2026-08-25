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
import { PurchaseInvoice } from '../purchase-invoices/purchase-invoice.models';
import { PurchaseInvoiceService } from '../purchase-invoices/purchase-invoice.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { SupplierPayment } from './supplier-payment.models';
import { SupplierPaymentService } from './supplier-payment.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-supplier-payment-list-page',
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

      <div class="spay-page">
        <header class="spay-page__header">
          <div>
            <h1>Supplier Payments</h1>
            <p class="spay-page__subtitle">Recording a payment settles a Posted invoice in full and posts its Journal Entry (Dr Payable, Cr Cash) immediately -- there is no separate draft/post step, and partial payments are not supported.</p>
          </div>
        </header>

        <p-card header="Record Payment">
          <form [formGroup]="form" (ngSubmit)="save()" class="spay-page__form">
            <div class="spay-page__row">
              <label class="spay-page__field">
                Invoice <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="purchaseInvoiceId" [options]="unpaidInvoices()" optionLabel="number" optionValue="id" placeholder="Select invoice...">
                  <ng-template #selectedItem let-selected>{{ invoiceLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ invoiceLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="spay-page__field">
                Payment Date <span class="spay-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="paymentDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="spay-page__field">
                Cash / Bank Account <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" placeholder="Select account...">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <label class="spay-page__field">
              Description
              <input pInputText formControlName="description" />
            </label>
            <div class="spay-page__form-actions">
              <p-button type="submit" [loading]="recording()" [disabled]="form.invalid" label="Record Payment" />
            </div>
          </form>
        </p-card>

        <p-card header="Payments">
          @if (payments().length === 0) {
            <div class="spay-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No payments recorded yet</p>
              <p class="billing-empty__subtitle">Record one using the form above.</p>
            </div>
          } @else {
            <p-table [value]="payments()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Supplier</th>
                  <th>Invoice</th>
                  <th>Date</th>
                  <th>Amount</th>
                </tr>
              </ng-template>
              <ng-template #body let-payment>
                <tr>
                  <td class="spay-page__number">{{ payment.number }}</td>
                  <td>{{ payment.supplierCode }} -- {{ payment.supplierName }}</td>
                  <td>{{ payment.purchaseInvoiceNumber }}</td>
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
  styleUrl: './supplier-payment-list.page.scss',
})
export class SupplierPaymentListPage {
  private readonly supplierPaymentService = inject(SupplierPaymentService);
  private readonly purchaseInvoiceService = inject(PurchaseInvoiceService);
  private readonly accountService = inject(AccountService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly payments = signal<SupplierPayment[]>([]);
  protected readonly invoices = signal<PurchaseInvoice[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly recording = signal(false);

  protected readonly unpaidInvoices = computed(() => this.invoices().filter((i) => i.status === 'Posted'));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));

  protected readonly form = this.formBuilder.nonNullable.group({
    purchaseInvoiceId: [null as string | null, Validators.required],
    paymentDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    cashAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  constructor() {
    this.loadPayments();
    this.purchaseInvoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
  }

  protected invoiceLabel(invoice: PurchaseInvoice | undefined): string {
    return invoice ? `${invoice.number} -- ${invoice.supplierCode} (${invoice.amount.toFixed(2)})` : '';
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.purchaseInvoiceId === null || value.cashAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.supplierPaymentService
      .record(
        {
          purchaseInvoiceId: value.purchaseInvoiceId,
          paymentDate: value.paymentDate,
          cashAccountId: value.cashAccountId,
          description: value.description || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Payment recorded.');
          this.form.reset({ paymentDate: today(), description: '' });
          this.recording.set(false);
          this.loadPayments();
          this.purchaseInvoiceService.list().subscribe((invoices) => this.invoices.set(invoices));
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to record payment.');
          this.recording.set(false);
        },
      });
  }

  private loadPayments(): void {
    this.supplierPaymentService.list().subscribe((payments) => this.payments.set(payments));
  }
}
