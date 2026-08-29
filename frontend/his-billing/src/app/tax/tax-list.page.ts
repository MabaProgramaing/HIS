import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TaxCode, TaxDirection, TaxSummary, TaxTransaction } from './tax.models';
import { TaxService } from './tax.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-tax-list-page',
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
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="tax-page">
        <header class="tax-page__header">
          <div>
            <h1>Tax</h1>
            <p class="tax-page__subtitle">Tax Codes hold a rate effective over a date range (spec §39-40). Recording a tax transaction posts just the tax portion -- the taxable amount itself is assumed already recorded elsewhere (a Sales/Purchase Invoice or manual entry). Output tax is collected on a sale (owed to the tax authority); Input tax is paid on a purchase (reclaimable).</p>
          </div>
        </header>

        <p-card header="New Tax Code">
          <form [formGroup]="createCodeForm" (ngSubmit)="createTaxCode()" class="tax-page__form">
            <div class="tax-page__row">
              <label class="tax-page__field">
                Code <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="VAT15" />
              </label>
              <label class="tax-page__field">
                Name <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" placeholder="Standard VAT" />
              </label>
              <label class="tax-page__field">
                Rate % <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" step="0.01" formControlName="rate" />
              </label>
              <label class="tax-page__field">
                Effective From <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="effectiveFrom" placeholder="YYYY-MM-DD" />
              </label>
              <label class="tax-page__field">
                Effective To
                <input pInputText formControlName="effectiveTo" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creatingCode()" [disabled]="createCodeForm.invalid" label="Create Tax Code" />
            </div>
          </form>
        </p-card>

        <p-card header="Tax Codes">
          @if (taxCodes().length === 0) {
            <div class="tax-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No tax codes yet</p>
              <p class="billing-empty__subtitle">Create one using the form above.</p>
            </div>
          } @else {
            <p-table [value]="taxCodes()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th class="tax-page__amount-col">Rate</th>
                  <th>Effective From</th>
                  <th>Effective To</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-taxCode>
                <tr>
                  <td class="tax-page__code">{{ taxCode.code }}</td>
                  <td>{{ taxCode.name }}</td>
                  <td class="tax-page__amount-col">{{ taxCode.rate | number: '1.2-2' }}%</td>
                  <td>{{ taxCode.effectiveFrom }}</td>
                  <td>{{ taxCode.effectiveTo || '—' }}</td>
                  <td><p-tag [severity]="taxCode.isActive ? 'success' : 'danger'" [value]="taxCode.isActive ? 'Active' : 'Inactive'" /></td>
                  <td>
                    @if (taxCode.isActive) {
                      <p-button severity="secondary" [text]="true" label="Deactivate" (onClick)="toggleActive(taxCode)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        <p-card header="Record Tax Transaction">
          <form [formGroup]="transactionForm" (ngSubmit)="recordTransaction()" class="tax-page__form">
            <div class="tax-page__row">
              <label class="tax-page__field">
                Tax Code <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="taxCodeId" [options]="activeTaxCodes()" optionLabel="code" optionValue="id" placeholder="Select tax code...">
                  <ng-template #selectedItem let-selected>{{ taxCodeLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ taxCodeLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="tax-page__field">
                Direction <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="direction" [options]="directions" optionLabel="label" optionValue="value" placeholder="Select direction..." />
              </label>
              <label class="tax-page__field">
                Taxable Amount <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.01" step="0.01" formControlName="taxableAmount" />
              </label>
              <label class="tax-page__field">
                Transaction Date <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="tax-page__field">
                Fiscal Period <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." />
              </label>
              <label class="tax-page__field">
                Tax Account (Payable/Receivable) <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="taxAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="Select account...">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="tax-page__field">
                Offset Account <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="offsetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="Select account...">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="recording()" [disabled]="transactionForm.invalid" label="Record Transaction" severity="secondary" />
            </div>
          </form>
        </p-card>

        <p-card header="Tax Summary">
          <div class="tax-page__row">
            <label class="tax-page__field">
              Through Fiscal Period <span class="tax-page__required" aria-hidden="true">*</span>
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="summaryPeriodId()" (ngModelChange)="onSummaryPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>

          @if (summary() !== null) {
            <div class="tax-page__summary">
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">Output Tax</span>
                <span class="tax-page__stat-value">{{ summary()!.totalOutputTax | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">Input Tax</span>
                <span class="tax-page__stat-value">{{ summary()!.totalInputTax | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">Net Tax Payable</span>
                <span class="tax-page__stat-value">{{ summary()!.netTaxPayable | number: '1.2-2' }}</span>
              </div>
            </div>
          }
        </p-card>

        <p-card header="Tax Transactions">
          @if (transactions().length === 0) {
            <div class="tax-page__empty">
              <p class="billing-empty__subtitle">No tax transactions recorded yet.</p>
            </div>
          } @else {
            <p-table [value]="transactions()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Date</th>
                  <th>Tax Code</th>
                  <th>Direction</th>
                  <th class="tax-page__amount-col">Taxable Amount</th>
                  <th class="tax-page__amount-col">Tax Amount</th>
                  <th>Description</th>
                </tr>
              </ng-template>
              <ng-template #body let-transaction>
                <tr>
                  <td>{{ transaction.transactionDate }}</td>
                  <td class="tax-page__code">{{ transaction.taxCodeCode }}</td>
                  <td><p-tag [severity]="transaction.direction === 'Output' ? 'info' : 'success'" [value]="transaction.direction" /></td>
                  <td class="tax-page__amount-col">{{ transaction.taxableAmount | number: '1.2-2' }}</td>
                  <td class="tax-page__amount-col">{{ transaction.taxAmount | number: '1.2-2' }}</td>
                  <td>{{ transaction.description || '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './tax-list.page.scss',
})
export class TaxListPage {
  private readonly taxService = inject(TaxService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly directions: { label: string; value: TaxDirection }[] = [
    { label: 'Output (collected on a sale)', value: 'Output' },
    { label: 'Input (paid on a purchase)', value: 'Input' },
  ];

  protected readonly taxCodes = signal<TaxCode[]>([]);
  protected readonly transactions = signal<TaxTransaction[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly summary = signal<TaxSummary | null>(null);
  protected readonly summaryPeriodId = signal<string | null>(null);
  protected readonly creatingCode = signal(false);
  protected readonly recording = signal(false);

  protected readonly activeTaxCodes = computed(() => this.taxCodes().filter((t) => t.isActive));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));

  protected readonly createCodeForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    rate: [null as number | null, [Validators.required, Validators.min(0)]],
    effectiveFrom: [today(), Validators.required],
    effectiveTo: [''],
  });

  protected readonly transactionForm = this.formBuilder.nonNullable.group({
    taxCodeId: [null as string | null, Validators.required],
    direction: [null as TaxDirection | null, Validators.required],
    taxableAmount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    transactionDate: [today(), Validators.required],
    fiscalPeriodId: [null as string | null, Validators.required],
    taxAccountId: [null as string | null, Validators.required],
    offsetAccountId: [null as string | null, Validators.required],
  });

  constructor() {
    this.loadTaxCodes();
    this.loadTransactions();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected taxCodeLabel(taxCode: TaxCode | undefined): string {
    return taxCode ? `${taxCode.code} -- ${taxCode.name} (${taxCode.rate}%)` : '';
  }

  protected onSummaryPeriodChange(fiscalPeriodId: string | null): void {
    this.summaryPeriodId.set(fiscalPeriodId);

    if (fiscalPeriodId === null) {
      this.summary.set(null);
      return;
    }

    this.taxService.summary(fiscalPeriodId).subscribe({
      next: (summary) => this.summary.set(summary),
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to load Tax Summary.'),
    });
  }

  protected toggleActive(taxCode: TaxCode): void {
    this.taxService.setCodeActive(taxCode.id, false).subscribe({
      next: () => {
        this.toastService.success('Tax code deactivated.');
        this.loadTaxCodes();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update tax code.'),
    });
  }

  protected createTaxCode(): void {
    if (this.createCodeForm.invalid) {
      return;
    }

    const value = this.createCodeForm.getRawValue();

    if (value.rate === null) {
      return;
    }

    this.creatingCode.set(true);

    this.taxService
      .createCode({ code: value.code, name: value.name, rate: value.rate, effectiveFrom: value.effectiveFrom, effectiveTo: value.effectiveTo || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Tax code created.');
          this.createCodeForm.reset({ code: '', name: '', rate: null, effectiveFrom: today(), effectiveTo: '' });
          this.creatingCode.set(false);
          this.loadTaxCodes();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create tax code.');
          this.creatingCode.set(false);
        },
      });
  }

  protected recordTransaction(): void {
    if (this.transactionForm.invalid) {
      return;
    }

    const value = this.transactionForm.getRawValue();

    if (
      value.taxCodeId === null ||
      value.direction === null ||
      value.taxableAmount === null ||
      value.fiscalPeriodId === null ||
      value.taxAccountId === null ||
      value.offsetAccountId === null
    ) {
      return;
    }

    this.recording.set(true);

    this.taxService
      .recordTransaction(
        {
          taxCodeId: value.taxCodeId,
          direction: value.direction,
          transactionDate: value.transactionDate,
          taxableAmount: value.taxableAmount,
          fiscalPeriodId: value.fiscalPeriodId,
          taxAccountId: value.taxAccountId,
          offsetAccountId: value.offsetAccountId,
          description: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Tax transaction recorded.');
          this.transactionForm.reset({
            taxCodeId: null,
            direction: null,
            taxableAmount: null,
            transactionDate: today(),
            fiscalPeriodId: null,
            taxAccountId: null,
            offsetAccountId: null,
          });
          this.recording.set(false);
          this.loadTransactions();
          const summaryPeriodId = this.summaryPeriodId();
          if (summaryPeriodId !== null) {
            this.onSummaryPeriodChange(summaryPeriodId);
          }
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to record tax transaction.');
          this.recording.set(false);
        },
      });
  }

  private loadTaxCodes(): void {
    this.taxService.listCodes(true).subscribe((taxCodes) => this.taxCodes.set(taxCodes));
  }

  private loadTransactions(): void {
    this.taxService.listTransactions().subscribe((transactions) => this.transactions.set(transactions));
  }
}
