import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { ACCRUAL_TYPES, Accrual, AccrualType } from './accrual.models';
import { AccrualService } from './accrual.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-accrual-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, DecimalPipe, FormsModule, ReactiveFormsModule, BillingNavComponent, ButtonModule, CardModule, DialogModule, InputTextModule, SelectModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="accrual-page">
        <header class="accrual-page__header">
          <div>
            <h1>Accruals</h1>
            <p class="accrual-page__subtitle">Recognize an Expense or Revenue amount before the real invoice arrives (spec §118). Recording an accrual posts its own Journal Entry immediately; reverse it once the real invoice arrives.</p>
          </div>
          <p-button label="Record Accrual" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
        </header>

        <p-dialog header="Record Accrual" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="create()" class="accrual-page__form">
            <div class="accrual-page__row">
              <label class="accrual-page__field">
                Type <span class="accrual-page__required" aria-hidden="true">*</span>
                <p-select formControlName="type" [options]="accrualTypes" placeholder="Select type..." />
              </label>
              <label class="accrual-page__field">
                Amount <span class="accrual-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" step="0.01" formControlName="amount" />
              </label>
              <label class="accrual-page__field">
                Entry Date <span class="accrual-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="entryDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <div class="accrual-page__row">
              <label class="accrual-page__field">
                {{ createForm.controls.type.value === 'RevenueAccrual' ? 'Accrued Revenue Receivable Account' : 'Accrued Expenses Payable Account' }}
                <span class="accrual-page__required" aria-hidden="true">*</span>
                <p-select [options]="accounts()" optionLabel="code" optionValue="id" placeholder="Select account..." formControlName="accrualAccountId">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="accrual-page__field">
                {{ createForm.controls.type.value === 'RevenueAccrual' ? 'Revenue Account' : 'Expense Account' }}
                <span class="accrual-page__required" aria-hidden="true">*</span>
                <p-select [options]="accounts()" optionLabel="code" optionValue="id" placeholder="Select account..." formControlName="recognitionAccountId">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="accrual-page__row">
              <label class="accrual-page__field">
                Fiscal Year <span class="accrual-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="code" optionValue="id" placeholder="Select fiscal year..." [ngModel]="selectedFiscalYearId()" (ngModelChange)="onSelectFiscalYear($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
              <label class="accrual-page__field">
                Fiscal Period <span class="accrual-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." />
              </label>
              <label class="accrual-page__field">
                Description
                <input pInputText formControlName="description" />
              </label>
              @if (activeCompanies().length > 0) {
                <label class="accrual-page__field">
                  Company
                  <p-select formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="(no company)" />
                </label>
              }
            </div>
            <div class="accrual-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" label="Record Accrual" />
            </div>
          </form>
        </p-dialog>

        <p-card header="Accruals">
          @if (accruals().length === 0) {
            <div class="accrual-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No accruals yet</p>
              <p class="billing-empty__subtitle">Record one using the button above.</p>
            </div>
          } @else {
            <p-table [value]="accruals()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Type</th>
                  <th>Accrual Account</th>
                  <th>Recognition Account</th>
                  <th class="accrual-page__amount-col">Amount</th>
                  <th>Date</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td class="accrual-page__code">{{ row.number }}</td>
                  <td>{{ row.type }}</td>
                  <td>{{ row.accrualAccountCode }} -- {{ row.accrualAccountName }}</td>
                  <td>{{ row.recognitionAccountCode }} -- {{ row.recognitionAccountName }}</td>
                  <td class="accrual-page__amount-col">{{ row.amount | number: '1.2-2' }}</td>
                  <td>{{ row.entryDate }}</td>
                  <td><p-tag [severity]="row.status === 'Posted' ? 'success' : 'secondary'" [value]="row.status" /></td>
                  <td>
                    @if (row.status === 'Posted') {
                      <p-button severity="secondary" [text]="true" label="Reverse" (onClick)="reverse(row)" />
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
  styleUrl: './accrual-list.page.scss',
})
export class AccrualListPage {
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly accrualService = inject(AccrualService);
  private readonly companyService = inject(CompanyService);
  protected readonly createDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly accrualTypes = ACCRUAL_TYPES;
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly accruals = signal<Accrual[]>([]);
  protected readonly creating = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    type: ['ExpenseAccrual' as AccrualType, Validators.required],
    accrualAccountId: [null as string | null, Validators.required],
    recognitionAccountId: [null as string | null, Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    fiscalPeriodId: [null as string | null, Validators.required],
    entryDate: [today(), Validators.required],
    description: [''],
    companyId: [null as string | null],
  });

  constructor() {
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.loadAccruals();
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected onSelectFiscalYear(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.createForm.controls.fiscalPeriodId.setValue(null);

    if (fiscalYearId !== null) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.accrualAccountId === null || value.recognitionAccountId === null || value.amount === null || value.fiscalPeriodId === null) {
      return;
    }

    this.creating.set(true);

    this.accrualService
      .create(
        {
          type: value.type,
          accrualAccountId: value.accrualAccountId,
          recognitionAccountId: value.recognitionAccountId,
          amount: value.amount,
          fiscalPeriodId: value.fiscalPeriodId,
          entryDate: value.entryDate,
          description: value.description || null,
          companyId: value.companyId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createDialogOpen.set(false);
          this.toastService.success('Accrual recorded.');
          this.createForm.reset({ type: 'ExpenseAccrual', accrualAccountId: null, recognitionAccountId: null, amount: null, fiscalPeriodId: null, entryDate: today(), description: '' });
          this.creating.set(false);
          this.loadAccruals();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.creating.set(false);
        },
      });
  }

  protected async reverse(accrual: Accrual): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Reverse accrual',
      message: `Reverse "${accrual.number}"? A new offsetting entry will be created and posted immediately, dated today.`,
      confirmLabel: 'Reverse',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id ?? this.createForm.controls.fiscalPeriodId.value;

    if (!fiscalPeriodId) {
      this.toastService.error('Select a fiscal year above first so a fiscal period is available for the reversal.');
      return;
    }

    this.accrualService.reverse(accrual.id, { fiscalPeriodId, entryDate: today(), description: `Reversal of ${accrual.number}` }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Accrual reversed.');
        this.loadAccruals();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  private loadAccruals(): void {
    this.accrualService.list().subscribe((accruals) => this.accruals.set(accruals));
  }
}
