import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
import { BankAccount, BankTransaction } from './bank-account.models';
import { BankAccountService } from './bank-account.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-bank-account-list-page',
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
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="bnk-page">
        <header class="bnk-page__header">
          <div>
            <h1>{{ 'bankAccounts.title' | translate }}</h1>
            <p class="bnk-page__subtitle">{{ 'bankAccounts.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'bankAccounts.newBankAccount' | translate" icon="pi pi-plus" (onClick)="createBankAccountDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'bankAccounts.newBankAccount' | translate" [modal]="true" [(visible)]="createBankAccountDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="createBankAccount()" class="bnk-page__form">
            <div class="bnk-page__row">
              <label class="bnk-page__field">
                {{ 'common.code' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="BNK1" />
              </label>
              <label class="bnk-page__field">
                {{ 'common.name' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'bankAccounts.form.namePlaceholder' | translate" />
              </label>
              <label class="bnk-page__field">
                {{ 'bankAccounts.form.glAccount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                <p-select formControlName="glAccountId" [options]="cashAccounts()" optionLabel="code" optionValue="id" [placeholder]="'bankAccounts.form.selectCashAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="bnk-page__row">
              <label class="bnk-page__field">
                {{ 'bankAccounts.form.bankName' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="bankName" placeholder="First National" />
              </label>
              <label class="bnk-page__field">
                {{ 'bankAccounts.form.accountNumber' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="accountNumber" />
              </label>
              <label class="bnk-page__field">
                IBAN
                <input pInputText formControlName="iban" />
              </label>
              <label class="bnk-page__field">
                SWIFT
                <input pInputText formControlName="swift" />
              </label>
            </div>
            <div class="bnk-page__form-actions">
              @if (cashAccounts().length === 0) {
                <span class="bnk-page__hint">{{ 'bankAccounts.form.noCashAccounts' | translate }}</span>
              } @else {
                <span></span>
              }
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" [label]="'bankAccounts.form.create' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'bankAccounts.listTitle' | translate">
          @if (bankAccounts().length === 0) {
            <div class="bnk-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-building-columns" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'bankAccounts.empty.title' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'bankAccounts.empty.subtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="bankAccounts()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedBankAccount" (onRowSelect)="onSelectBankAccount($event.data)">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'bankAccounts.columns.bank' | translate }}</th>
                  <th>{{ 'bankAccounts.form.glAccount' | translate }}</th>
                  <th>{{ 'bankAccounts.columns.company' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-bankAccount>
                <tr [pSelectableRow]="bankAccount">
                  <td class="bnk-page__code">{{ bankAccount.code }}</td>
                  <td>{{ bankAccount.name }}</td>
                  <td>{{ bankAccount.bankName }} -- {{ bankAccount.accountNumber }}</td>
                  <td>{{ bankAccount.glAccountCode }} -- {{ bankAccount.glAccountName }}</td>
                  <td (click)="$event.stopPropagation()">
                    <p-select
                      [options]="activeCompanies()"
                      optionLabel="code"
                      optionValue="id"
                      placeholder="--"
                      [showClear]="true"
                      [ngModel]="bankAccount.companyId"
                      (ngModelChange)="assignCompany(bankAccount, $event)"
                      [ngModelOptions]="{ standalone: true }"
                      [ariaLabel]="'bankAccounts.companyOf' | translate: { code: bankAccount.code }"
                    />
                  </td>
                  <td><p-tag [severity]="bankAccount.isActive ? 'success' : 'danger'" [value]="(bankAccount.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td>
                    <p-button
                      severity="secondary"
                      [text]="true"
                      [label]="(bankAccount.isActive ? 'common.deactivate' : 'bankAccounts.reactivate') | translate"
                      (onClick)="toggleActive(bankAccount)"
                    />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (selectedBankAccount() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'bankAccounts.recordTransaction' | translate: { code: selectedBankAccount()!.code }" icon="pi pi-plus" (onClick)="recordTransactionDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'bankAccounts.recordTransaction' | translate: { code: selectedBankAccount()!.code }" [modal]="true" [(visible)]="recordTransactionDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
            <div class="bnk-page__tx-forms">
              <form [formGroup]="depositForm" (ngSubmit)="deposit()" class="bnk-page__form">
                <h3>{{ 'bankAccounts.deposit' | translate }}</h3>
                <div class="bnk-page__row">
                  <label class="bnk-page__field">
                    {{ 'bankAccounts.form.fiscalPeriod' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'bankAccounts.form.selectPeriod' | translate" />
                  </label>
                  <label class="bnk-page__field">
                    {{ 'common.date' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="bnk-page__field">
                    {{ 'common.amount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                  </label>
                </div>
                <label class="bnk-page__field">
                  {{ 'bankAccounts.form.offsetAccount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="offsetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'bankAccounts.form.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="bnk-page__field">
                  {{ 'common.description' | translate }}
                  <input pInputText formControlName="description" />
                </label>
                <div class="bnk-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="depositing()" [disabled]="depositForm.invalid" [label]="'bankAccounts.recordDeposit' | translate" />
                </div>
              </form>

              <form [formGroup]="withdrawalForm" (ngSubmit)="withdraw()" class="bnk-page__form">
                <h3>{{ 'bankAccounts.withdrawal' | translate }}</h3>
                <div class="bnk-page__row">
                  <label class="bnk-page__field">
                    {{ 'bankAccounts.form.fiscalPeriod' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'bankAccounts.form.selectPeriod' | translate" />
                  </label>
                  <label class="bnk-page__field">
                    {{ 'common.date' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="bnk-page__field">
                    {{ 'common.amount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                  </label>
                </div>
                <label class="bnk-page__field">
                  {{ 'bankAccounts.form.offsetAccount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="offsetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'bankAccounts.form.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="bnk-page__field">
                  {{ 'common.description' | translate }}
                  <input pInputText formControlName="description" />
                </label>
                <div class="bnk-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="withdrawing()" [disabled]="withdrawalForm.invalid" [label]="'bankAccounts.recordWithdrawal' | translate" severity="secondary" />
                </div>
              </form>

              <form [formGroup]="transferForm" (ngSubmit)="transfer()" class="bnk-page__form">
                <h3>{{ 'bankAccounts.transferTitle' | translate }}</h3>
                <div class="bnk-page__row">
                  <label class="bnk-page__field">
                    {{ 'bankAccounts.form.fiscalPeriod' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'bankAccounts.form.selectPeriod' | translate" />
                  </label>
                  <label class="bnk-page__field">
                    {{ 'common.date' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="bnk-page__field">
                    {{ 'common.amount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                  </label>
                </div>
                <label class="bnk-page__field">
                  {{ 'bankAccounts.form.toBankAccount' | translate }} <span class="bnk-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="toBankAccountId" [options]="otherBankAccounts()" optionLabel="code" optionValue="id" [placeholder]="'bankAccounts.form.selectDestination' | translate" />
                </label>
                <label class="bnk-page__field">
                  {{ 'common.description' | translate }}
                  <input pInputText formControlName="description" />
                </label>
                <div class="bnk-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="transferring()" [disabled]="transferForm.invalid" [label]="'bankAccounts.recordTransfer' | translate" severity="secondary" />
                </div>
              </form>
            </div>
          </p-dialog>

          <p-card [header]="'bankAccounts.transactionHistory' | translate: { code: selectedBankAccount()!.code }">
            @if (transactions().length === 0) {
              <div class="bnk-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'bankAccounts.noTransactions.title' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'bankAccounts.noTransactions.subtitle' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="transactions()" [loading]="loadingTransactions()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'bankAccounts.columns.number' | translate }}</th>
                    <th>{{ 'common.date' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'bankAccounts.columns.counterparty' | translate }}</th>
                    <th class="bnk-page__amount-col">{{ 'common.amount' | translate }}</th>
                    <th>{{ 'common.description' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-tx>
                  <tr>
                    <td class="bnk-page__code">{{ tx.number }}</td>
                    <td>{{ tx.transactionDate }}</td>
                    <td><p-tag [severity]="txSeverity(tx.type)" [value]="('bankAccounts.txType.' + tx.type) | translate" /></td>
                    <td>{{ tx.counterpartyAccountCode }} -- {{ tx.counterpartyAccountName }}</td>
                    <td class="bnk-page__amount-col">{{ tx.amount | number: '1.2-2' }}</td>
                    <td>{{ tx.description || '—' }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './bank-account-list.page.scss',
})
export class BankAccountListPage {
  private readonly bankAccountService = inject(BankAccountService);
  private readonly companyService = inject(CompanyService);
  protected readonly recordTransactionDialogOpen = signal(false);
  protected readonly createBankAccountDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly bankAccounts = signal<BankAccount[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedBankAccount = signal<BankAccount | null>(null);
  protected readonly transactions = signal<BankTransaction[]>([]);
  protected readonly loadingTransactions = signal(false);
  protected readonly creating = signal(false);
  protected readonly depositing = signal(false);
  protected readonly withdrawing = signal(false);
  protected readonly transferring = signal(false);

  protected readonly cashAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount && a.isActive && a.isCashAccount));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly otherBankAccounts = computed(() => {
    const current = this.selectedBankAccount();
    return this.bankAccounts().filter((a) => a.isActive && a.id !== current?.id);
  });

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    bankName: ['', Validators.required],
    accountNumber: ['', Validators.required],
    glAccountId: [null as string | null, Validators.required],
    iban: [''],
    swift: [''],
  });

  protected readonly depositForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    offsetAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  protected readonly withdrawalForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    offsetAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  protected readonly transferForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    toBankAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  constructor() {
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.loadBankAccounts();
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

  protected txSeverity(type: BankTransaction['type']): 'success' | 'danger' | 'info' {
    if (type === 'Deposit' || type === 'TransferIn') return 'success';
    if (type === 'Withdrawal' || type === 'TransferOut') return 'danger';
    return 'info';
  }

  protected onSelectBankAccount(bankAccount: BankAccount | BankAccount[] | undefined): void {
    if (!bankAccount || Array.isArray(bankAccount)) {
      return;
    }

    this.selectedBankAccount.set(bankAccount);
    this.loadTransactions(bankAccount.id);
  }

  protected toggleActive(bankAccount: BankAccount): void {
    this.bankAccountService.setActive(bankAccount.id, !bankAccount.isActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(bankAccount.isActive ? 'bankAccounts.toast.deactivated' : 'bankAccounts.toast.reactivated'));
        this.loadBankAccounts();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('bankAccounts.toast.updateFailed')),
    });
  }

  protected createBankAccount(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.glAccountId === null) {
      return;
    }

    this.creating.set(true);

    this.bankAccountService
      .create(
        {
          code: value.code,
          name: value.name,
          bankName: value.bankName,
          accountNumber: value.accountNumber,
          glAccountId: value.glAccountId,
          iban: value.iban || null,
          swift: value.swift || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createBankAccountDialogOpen.set(false);
          this.toastService.success(this.translate.instant('bankAccounts.toast.created'));
          this.createForm.reset({ code: '', name: '', bankName: '', accountNumber: '', glAccountId: null, iban: '', swift: '' });
          this.creating.set(false);
          this.loadBankAccounts();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('bankAccounts.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected deposit(): void {
    const bankAccount = this.selectedBankAccount();

    if (this.depositForm.invalid || bankAccount === null) {
      return;
    }

    const value = this.depositForm.getRawValue();

    if (value.fiscalPeriodId === null || value.amount === null || value.offsetAccountId === null) {
      return;
    }

    this.depositing.set(true);

    this.bankAccountService
      .deposit(
        {
          bankAccountId: bankAccount.id,
          fiscalPeriodId: value.fiscalPeriodId,
          transactionDate: value.transactionDate,
          amount: value.amount,
          offsetAccountId: value.offsetAccountId,
          description: value.description || null,
          referenceNumber: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordTransactionDialogOpen.set(false);
          this.toastService.success(this.translate.instant('bankAccounts.toast.depositRecorded'));
          this.depositForm.patchValue({ amount: null, description: '' });
          this.depositing.set(false);
          this.loadTransactions(bankAccount.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('bankAccounts.toast.depositFailed'));
          this.depositing.set(false);
        },
      });
  }

  protected withdraw(): void {
    const bankAccount = this.selectedBankAccount();

    if (this.withdrawalForm.invalid || bankAccount === null) {
      return;
    }

    const value = this.withdrawalForm.getRawValue();

    if (value.fiscalPeriodId === null || value.amount === null || value.offsetAccountId === null) {
      return;
    }

    this.withdrawing.set(true);

    this.bankAccountService
      .withdraw(
        {
          bankAccountId: bankAccount.id,
          fiscalPeriodId: value.fiscalPeriodId,
          transactionDate: value.transactionDate,
          amount: value.amount,
          offsetAccountId: value.offsetAccountId,
          description: value.description || null,
          referenceNumber: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordTransactionDialogOpen.set(false);
          this.toastService.success(this.translate.instant('bankAccounts.toast.withdrawalRecorded'));
          this.withdrawalForm.patchValue({ amount: null, description: '' });
          this.withdrawing.set(false);
          this.loadTransactions(bankAccount.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('bankAccounts.toast.withdrawalFailed'));
          this.withdrawing.set(false);
        },
      });
  }

  protected transfer(): void {
    const bankAccount = this.selectedBankAccount();

    if (this.transferForm.invalid || bankAccount === null) {
      return;
    }

    const value = this.transferForm.getRawValue();

    if (value.fiscalPeriodId === null || value.amount === null || value.toBankAccountId === null) {
      return;
    }

    this.transferring.set(true);

    this.bankAccountService
      .transfer(
        {
          fromBankAccountId: bankAccount.id,
          toBankAccountId: value.toBankAccountId,
          fiscalPeriodId: value.fiscalPeriodId,
          transactionDate: value.transactionDate,
          amount: value.amount,
          description: value.description || null,
          referenceNumber: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordTransactionDialogOpen.set(false);
          this.toastService.success(this.translate.instant('bankAccounts.toast.transferRecorded'));
          this.transferForm.patchValue({ amount: null, toBankAccountId: null, description: '' });
          this.transferring.set(false);
          this.loadTransactions(bankAccount.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('bankAccounts.toast.transferFailed'));
          this.transferring.set(false);
        },
      });
  }

  /** Later postings carry the new company; what is already posted keeps its own. */
  protected assignCompany(item: BankAccount, companyId: string | null): void {
    this.companyService.assign('bank-accounts', item.id, companyId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(companyId ? 'bankAccounts.toast.companyAssigned' : 'bankAccounts.toast.companyCleared'));
        this.loadBankAccounts();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('bankAccounts.toast.assignCompanyFailed')),
    });
  }

  private loadBankAccounts(): void {
    this.bankAccountService.list(true).subscribe((bankAccounts) => {
      this.bankAccounts.set(bankAccounts);

      const selected = this.selectedBankAccount();
      if (selected !== null) {
        const refreshed = bankAccounts.find((a) => a.id === selected.id) ?? null;
        this.selectedBankAccount.set(refreshed);
      }
    });
  }

  private loadTransactions(bankAccountId: string): void {
    this.loadingTransactions.set(true);

    this.bankAccountService.listTransactions(bankAccountId).subscribe({
      next: (transactions) => {
        this.transactions.set(transactions);
        this.loadingTransactions.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('bankAccounts.toast.loadTransactionsFailed'));
        this.loadingTransactions.set(false);
      },
    });
  }
}
