import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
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

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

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
          <div [formGroup]="form" class="spay-page__form">
            <div class="spay-page__row">
              <label class="spay-page__field">
                {{ 'common.supplier' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select [options]="suppliers()" optionLabel="code" optionValue="id" [placeholder]="'supplierPayments.selectSupplier' | translate" [ngModel]="selectedSupplierId()" (ngModelChange)="onSupplierChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="spay-page__field">
                {{ 'supplierPayments.fiscalYear' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'supplierPayments.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="spay-page__field">
                {{ 'supplierPayments.fiscalPeriod' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'supplierPayments.selectPeriod' | translate" />
              </label>
              <label class="spay-page__field">
                {{ 'supplierPayments.cashBankAccount' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'supplierPayments.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
          </div>
        </p-card>

        <p-dialog [header]="'supplierPayments.recordPayment' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="spay-page__form">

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

            <div class="spay-page__row">
              <label class="spay-page__field">
                {{ 'supplierPayments.paymentDate' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="paymentDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            @if (foreignCurrency(); as currency) {
              <label class="spay-page__field">
                {{ 'supplierPayments.exchangeRateLabel' | translate: { from: currency, to: baseCurrencyCode() } }}
                <input pInputText type="number" min="0" step="any" formControlName="exchangeRate" [placeholder]="'supplierPayments.recordedRatePlaceholder' | translate" />
                <span class="spay-page__hint">{{ 'supplierPayments.exchangeRateHint' | translate }}</span>
              </label>
            }
            <label class="spay-page__field">
              {{ 'supplierPayments.referenceLabel' | translate }}
              <input pInputText formControlName="paymentReference" maxlength="64" />
              <span class="spay-page__hint">{{ 'supplierPayments.referenceHint' | translate }}</span>
            </label>
            @if (branches().length > 0) {
              <label class="spay-page__field">
                {{ 'common.branch' | translate }}
                <p-select formControlName="branchId" [options]="branches()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'supplierPayments.noBranch' | translate" />
              </label>
            }
            <label class="spay-page__field">
              {{ 'common.description' | translate }}
              <input pInputText formControlName="description" />
            </label>
            <div class="spay-page__form-actions">
              <span class="spay-page__total">{{ 'supplierPayments.totalLabel' | translate: { total: (selectedTotal() | number: '1.2-2') } }}</span>
              <p-button type="submit" [loading]="recording()" [disabled]="form.invalid || selectedTotal() === 0" [label]="'supplierPayments.recordPayment' | translate" />
            </div>
          </form>
        </p-dialog>

        @if (selectedSupplierId() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'supplierPayments.recordAdvanceTitle' | translate" icon="pi pi-plus" (onClick)="saveAdvanceDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'supplierPayments.recordAdvanceTitle' | translate" [modal]="true" [(visible)]="saveAdvanceDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="spay-page__subtitle">{{ 'supplierPayments.advanceHint' | translate }}</p>
            <form [formGroup]="advanceForm" (ngSubmit)="saveAdvance()" class="spay-page__form">
              <div class="spay-page__row">
                @if (activeCompanies().length > 0) {
                  <label class="spay-page__field">
                    {{ 'supplierPayments.company' | translate }}
                    <p-select formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'supplierPayments.noCompany' | translate" />
                  </label>
                }
                <label class="spay-page__field">
                  {{ 'supplierPayments.advanceAccount' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="advanceAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'supplierPayments.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="spay-page__field">
                  {{ 'common.amount' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <label class="spay-page__field">
                {{ 'supplierPayments.referenceLabel' | translate }}
                <input pInputText formControlName="paymentReference" maxlength="64" />
              </label>
              <label class="spay-page__field">
                {{ 'common.description' | translate }}
                <input pInputText formControlName="description" />
              </label>
              <div class="spay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recordingAdvance()" [disabled]="advanceForm.invalid || form.get('fiscalPeriodId')!.invalid || form.get('cashAccountId')!.invalid" [label]="'supplierPayments.recordAdvance' | translate" severity="secondary" />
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
            <form [formGroup]="creditForm" (ngSubmit)="saveCredit()" class="spay-page__form">
              <div class="spay-page__row">
                <label class="spay-page__field">
                  {{ 'supplierPayments.sourceAdvance' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourcePaymentId" [options]="creditPayments()" optionLabel="number" optionValue="id" [placeholder]="'supplierPayments.selectAdvance' | translate">
                    <ng-template #selectedItem let-selected>{{ creditPaymentLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditPaymentLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="spay-page__field">
                  {{ 'supplierPayments.invoice' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="purchaseInvoiceId" [options]="eligibleInvoices()" optionLabel="number" optionValue="id" [placeholder]="'supplierPayments.selectInvoice' | translate" />
                </label>
                <label class="spay-page__field">
                  {{ 'common.amount' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="spay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="applyingCredit()" [disabled]="creditForm.invalid" [label]="'supplierPayments.applyCredit' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <div class="billing-actions-row">
            <p-button [label]="'supplierPayments.refundCredit' | translate" icon="pi pi-plus" (onClick)="saveRefundDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'supplierPayments.refundCredit' | translate" [modal]="true" [(visible)]="saveRefundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="spay-page__subtitle">{{ 'supplierPayments.refundCreditHint' | translate }}</p>
            <form [formGroup]="refundForm" (ngSubmit)="saveRefund()" class="spay-page__form">
              <div class="spay-page__row">
                <label class="spay-page__field">
                  {{ 'supplierPayments.sourceAdvance' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourcePaymentId" [options]="creditPayments()" optionLabel="number" optionValue="id" [placeholder]="'supplierPayments.selectAdvance' | translate">
                    <ng-template #selectedItem let-selected>{{ creditPaymentLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ creditPaymentLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="spay-page__field">
                  {{ 'supplierPayments.cashBankAccount' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="cashAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'supplierPayments.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="spay-page__field">
                  {{ 'common.amount' | translate }} <span class="spay-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="spay-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="refundingCredit()" [disabled]="refundForm.invalid" [label]="'supplierPayments.refundCredit' | translate" severity="secondary" />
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
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly form = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    paymentDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    cashAccountId: [null as string | null, Validators.required],
    exchangeRate: [null as number | null],
    branchId: [null as string | null],
    paymentReference: [''],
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
    this.payments().filter((p) => p.supplierId === this.selectedSupplierId() && p.status === 'Posted' && p.remainingCredit > 0),
  );

  protected readonly creditForm = this.formBuilder.nonNullable.group({
    sourcePaymentId: [null as string | null, Validators.required],
    purchaseInvoiceId: [null as string | null, Validators.required],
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
    const supplierId = this.selectedSupplierId();
    const selected = this.allocationRows().filter((r) => r.selected && r.amount > 0);

    if (this.form.invalid || supplierId === null || selected.length === 0) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.fiscalPeriodId === null || value.cashAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.supplierPaymentService
      .record(
        {
          supplierId,
          fiscalPeriodId: value.fiscalPeriodId,
          paymentDate: value.paymentDate,
          cashAccountId: value.cashAccountId,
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
          this.form.patchValue({ description: '', paymentReference: '', exchangeRate: null });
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
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;
    const cashAccountId = this.form.getRawValue().cashAccountId;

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
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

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
    const fiscalPeriodId = this.form.getRawValue().fiscalPeriodId;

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
