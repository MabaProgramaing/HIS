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
import { DialogModule } from 'primeng/dialog';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { PettyCashFund, PettyCashTransaction } from './petty-cash.models';
import { PettyCashService } from './petty-cash.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-petty-cash-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [DecimalPipe],
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pcf-page">
        <header class="pcf-page__header">
          <div>
            <h1>{{ 'pettyCash.title' | translate }}</h1>
            <p class="pcf-page__subtitle" [innerHTML]="'pettyCash.subtitle' | translate"></p>
          </div>
          <p-button [label]="'pettyCash.newFund' | translate" icon="pi pi-plus" (onClick)="createFundDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'pettyCash.newFund' | translate" [modal]="true" [(visible)]="createFundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form (ngSubmit)="createFund()" class="pcf-page__form">
            <pf-dynamic-form [definition]="createFundDefinition()" [form]="createForm" />
            <div class="pcf-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'pettyCash.form.create' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="funds()"
          [columns]="fundColumns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'pettyCash.listTitle' | translate"
          [clickableRows]="true"
          [rowActions]="fundRowActions()"
          (rowClick)="onSelectFund($event)"
        >
          <ng-template glCell="company" let-fund>
            <p-select
              (click)="$event.stopPropagation()"
              [options]="activeCompanies()"
              optionLabel="code"
              optionValue="id"
              placeholder="--"
              [showClear]="true"
              [ngModel]="fund.companyId"
              (ngModelChange)="assignCompany(fund, $event)"
              [ngModelOptions]="{ standalone: true }"
              [ariaLabel]="'pettyCash.companyOf' | translate: { code: fund.code }"
            />
          </ng-template>
          <ng-template glCell="status" let-fund>
            <p-tag [severity]="fund.isActive ? 'success' : 'danger'" [value]="(fund.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>

        @if (selectedFund() !== null) {
          <p-card [header]="'pettyCash.balanceFor' | translate: { code: selectedFund()!.code }">
            <div class="pcf-page__balance-card">
              <span class="pcf-page__balance-label">{{ 'pettyCash.cashOnHand' | translate }}</span>
              <span class="pcf-page__balance-value">{{ balance() ?? '—' }}</span>
            </div>
          </p-card>

          @if (selectedFund()!.isActive) {
            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.fundTopUp' | translate" icon="pi pi-plus" (onClick)="fundDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.fundTopUp' | translate" [modal]="true" [(visible)]="fundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <form (ngSubmit)="fund()" class="pcf-page__form">
                <pf-dynamic-form [definition]="fundDefinition()" [form]="fundForm" />
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="funding()" [disabled]="!fundFormState.valid()" [label]="'pettyCash.fund' | translate" />
                </div>
              </form>
            </p-dialog>

            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.recordExpenseVoucher' | translate" icon="pi pi-plus" (onClick)="recordExpenseDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.recordExpenseVoucher' | translate" [modal]="true" [(visible)]="recordExpenseDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="pcf-page__subtitle">{{ 'pettyCash.expenseHint' | translate }}</p>
              <form (ngSubmit)="recordExpense()" class="pcf-page__form">
                <pf-dynamic-form [definition]="expenseDefinition()" [form]="expenseForm" />
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="recordingExpense()" [disabled]="!expenseFormState.valid()" [label]="'pettyCash.recordExpense' | translate" severity="secondary" />
                </div>
              </form>
            </p-dialog>

            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.replenish' | translate" icon="pi pi-plus" (onClick)="replenishDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.replenish' | translate" [modal]="true" [(visible)]="replenishDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="pcf-page__subtitle">{{ 'pettyCash.replenishHint' | translate }}</p>
              <form (ngSubmit)="replenish()" class="pcf-page__form">
                <pf-dynamic-form [definition]="replenishDefinition()" [form]="replenishForm" />
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="replenishing()" [disabled]="!replenishFormState.valid()" [label]="'pettyCash.replenish' | translate" severity="secondary" />
                </div>
              </form>
            </p-dialog>

            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.settleTitle' | translate" icon="pi pi-plus" (onClick)="settleDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.settleTitle' | translate" [modal]="true" [(visible)]="settleDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="pcf-page__subtitle">{{ 'pettyCash.settleHint' | translate }}</p>
              <form (ngSubmit)="settle()" class="pcf-page__form">
                <pf-dynamic-form [definition]="settleDefinition()" [form]="settleForm" />
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="settling()" [disabled]="!settleFormState.valid()" [label]="'pettyCash.settleFund' | translate" severity="danger" />
                </div>
              </form>
            </p-dialog>
          }

          <gl-data-table
            [items]="transactions()"
            [columns]="transactionColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [loading]="loadingTransactions()"
            [title]="'pettyCash.transactionHistory' | translate: { code: selectedFund()!.code }"
          >
            <ng-template glCell="type" let-tx>
              <p-tag [severity]="txSeverity(tx.type)" [value]="('pettyCash.txType.' + tx.type) | translate" />
            </ng-template>
            <ng-template glCell="reimbursementStatus" let-tx>
              @if (tx.type === 'Expense') {
                @if (tx.isOutstanding) {
                  <p-tag severity="warn" [value]="'pettyCash.outstanding' | translate" />
                } @else {
                  <p-tag severity="success" [value]="'pettyCash.reimbursed' | translate" />
                }
              }
            </ng-template>
          </gl-data-table>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './petty-cash.page.scss',
})
export class PettyCashPage {
  private readonly pettyCashService = inject(PettyCashService);
  private readonly companyService = inject(CompanyService);
  protected readonly createFundDialogOpen = signal(false);
  protected readonly fundDialogOpen = signal(false);
  protected readonly recordExpenseDialogOpen = signal(false);
  protected readonly replenishDialogOpen = signal(false);
  protected readonly settleDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly funds = signal<PettyCashFund[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFund = signal<PettyCashFund | null>(null);
  protected readonly balance = signal<number | null>(null);
  protected readonly transactions = signal<PettyCashTransaction[]>([]);
  protected readonly loadingTransactions = signal(false);
  protected readonly creating = signal(false);
  protected readonly funding = signal(false);
  protected readonly recordingExpense = signal(false);
  protected readonly replenishing = signal(false);
  protected readonly settling = signal(false);

  protected readonly cashAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount && a.isActive && a.isCashAccount));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly cashAccountOptions = computed<readonly FieldOption[]>(() => this.cashAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly postingAccountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));

  private static readonly CREATE_FUND_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'custodianName', fieldType: 'text', required: true },
    { key: 'fundAccountId', fieldType: 'select', required: true },
    { key: 'imprestAmount', fieldType: 'number', required: true, validators: [Validators.min(0)] },
  ];

  protected readonly createForm = buildFormGroup({ id: 'petty-cash-create-fund', fields: PettyCashPage.CREATE_FUND_FIELDS });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createFundDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'petty-cash-create-fund',
      fields: [
        { ...PettyCashPage.CREATE_FUND_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'PCF1' } },
        { ...PettyCashPage.CREATE_FUND_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: this.translate.instant('pettyCash.form.namePlaceholder') } },
        { ...PettyCashPage.CREATE_FUND_FIELDS[2], label: this.translate.instant('pettyCash.form.custodian') },
        { ...PettyCashPage.CREATE_FUND_FIELDS[3], label: this.translate.instant('pettyCash.form.glAccount'), props: { options: this.cashAccountOptions(), placeholder: this.translate.instant('pettyCash.form.selectCashAccount') } },
        { ...PettyCashPage.CREATE_FUND_FIELDS[4], label: this.translate.instant('pettyCash.form.imprestAmount'), props: { min: 0, step: 0.01 } },
      ],
    };
  });

  private static readonly FUND_FIELDS: readonly FieldDefinition[] = [
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'transactionDate', fieldType: 'date', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'sourceAccountId', fieldType: 'select', required: true },
  ];

  protected readonly fundForm = buildFormGroup({ id: 'petty-cash-fund', fields: PettyCashPage.FUND_FIELDS }, { transactionDate: today() });
  protected readonly fundFormState = trackFormInstanceState(this.fundForm);

  protected readonly fundDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'petty-cash-fund',
      fields: [
        { ...PettyCashPage.FUND_FIELDS[0], label: this.translate.instant('pettyCash.form.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('pettyCash.form.selectPeriod') } },
        { ...PettyCashPage.FUND_FIELDS[1], label: this.translate.instant('common.date') },
        { ...PettyCashPage.FUND_FIELDS[2], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
        { ...PettyCashPage.FUND_FIELDS[3], label: this.translate.instant('pettyCash.form.sourceAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('pettyCash.form.selectAccount') } },
      ],
    };
  });

  private static readonly EXPENSE_FIELDS: readonly FieldDefinition[] = [
    { key: 'transactionDate', fieldType: 'date', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'expenseAccountId', fieldType: 'select', required: true },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly expenseForm = buildFormGroup({ id: 'petty-cash-expense', fields: PettyCashPage.EXPENSE_FIELDS }, { transactionDate: today() });
  protected readonly expenseFormState = trackFormInstanceState(this.expenseForm);

  protected readonly expenseDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'petty-cash-expense',
      fields: [
        { ...PettyCashPage.EXPENSE_FIELDS[0], label: this.translate.instant('common.date') },
        { ...PettyCashPage.EXPENSE_FIELDS[1], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
        { ...PettyCashPage.EXPENSE_FIELDS[2], label: this.translate.instant('pettyCash.form.expenseAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('pettyCash.form.selectAccount') } },
        { ...PettyCashPage.EXPENSE_FIELDS[3], label: this.translate.instant('common.description') },
      ],
    };
  });

  private static readonly REPLENISH_FIELDS: readonly FieldDefinition[] = [
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'transactionDate', fieldType: 'date', required: true },
    { key: 'sourceAccountId', fieldType: 'select', required: true },
  ];

  protected readonly replenishForm = buildFormGroup({ id: 'petty-cash-replenish', fields: PettyCashPage.REPLENISH_FIELDS }, { transactionDate: today() });
  protected readonly replenishFormState = trackFormInstanceState(this.replenishForm);

  protected readonly replenishDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'petty-cash-replenish',
      fields: [
        { ...PettyCashPage.REPLENISH_FIELDS[0], label: this.translate.instant('pettyCash.form.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('pettyCash.form.selectPeriod') } },
        { ...PettyCashPage.REPLENISH_FIELDS[1], label: this.translate.instant('common.date') },
        { ...PettyCashPage.REPLENISH_FIELDS[2], label: this.translate.instant('pettyCash.form.sourceAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('pettyCash.form.selectAccount') } },
      ],
    };
  });

  private static readonly SETTLE_FIELDS: readonly FieldDefinition[] = [
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'settlementDate', fieldType: 'date', required: true },
    { key: 'destinationAccountId', fieldType: 'select', required: true },
  ];

  protected readonly settleForm = buildFormGroup({ id: 'petty-cash-settle', fields: PettyCashPage.SETTLE_FIELDS }, { settlementDate: today() });
  protected readonly settleFormState = trackFormInstanceState(this.settleForm);

  protected readonly settleDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'petty-cash-settle',
      fields: [
        { ...PettyCashPage.SETTLE_FIELDS[0], label: this.translate.instant('pettyCash.form.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('pettyCash.form.selectPeriod') } },
        { ...PettyCashPage.SETTLE_FIELDS[1], label: this.translate.instant('common.date') },
        { ...PettyCashPage.SETTLE_FIELDS[2], label: this.translate.instant('pettyCash.form.destinationAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('pettyCash.form.selectAccount') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.loadFunds();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected readonly fundColumns = computed<DataTableColumn<PettyCashFund>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'custodian', header: this.translate.instant('pettyCash.form.custodian'), cell: (row) => row.custodianName },
      { key: 'glAccount', header: this.translate.instant('pettyCash.form.glAccount'), cell: (row) => `${row.fundAccountCode} -- ${row.fundAccountName}` },
      { key: 'imprest', header: this.translate.instant('pettyCash.columns.imprest'), cell: (row) => this.decimalPipe.transform(row.imprestAmount, '1.2-2') ?? '' },
      { key: 'company', header: this.translate.instant('pettyCash.columns.company'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly fundRowActions = computed<DataTableRowAction<PettyCashFund>[]>(() => {
    this.translate.currentLang();
    return [{ icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), severity: 'danger', visible: (row) => row.isActive, onClick: (row) => this.toggleActive(row) }];
  });

  protected readonly transactionColumns = computed<DataTableColumn<PettyCashTransaction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('pettyCash.columns.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.transactionDate },
      { key: 'type', header: this.translate.instant('common.type'), exportable: false },
      { key: 'account', header: this.translate.instant('common.account'), cell: (row) => `${row.expenseAccountCode || row.counterpartyAccountCode} -- ${row.expenseAccountName || row.counterpartyAccountName}` },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => this.decimalPipe.transform(row.amount, '1.2-2') ?? '' },
      { key: 'description', header: this.translate.instant('common.description'), cell: (row) => row.description || '—' },
      { key: 'reimbursementStatus', header: '', exportable: false },
    ];
  });

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected txSeverity(type: PettyCashTransaction['type']): 'success' | 'danger' | 'info' | 'secondary' {
    if (type === 'Funding' || type === 'Replenishment') return 'success';
    if (type === 'Settlement') return 'info';
    return 'secondary';
  }

  protected onSelectFund(fund: PettyCashFund): void {
    this.selectedFund.set(fund);
    this.refresh(fund.id);
  }

  protected toggleActive(fund: PettyCashFund): void {
    this.pettyCashService.setActive(fund.id, false).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('pettyCash.toast.deactivated'));
        this.loadFunds();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.updateFailed')),
    });
  }

  protected createFund(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.fundAccountId === null || value.imprestAmount === null) {
      return;
    }

    this.creating.set(true);

    this.pettyCashService
      .create(
        { code: value.code, name: value.name, custodianName: value.custodianName, fundAccountId: value.fundAccountId, imprestAmount: value.imprestAmount },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createFundDialogOpen.set(false);
          this.toastService.success(this.translate.instant('pettyCash.toast.created'));
          this.createForm.reset({ code: '', name: '', custodianName: '', fundAccountId: null, imprestAmount: null });
          this.creating.set(false);
          this.loadFunds();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected fund(): void {
    const fund = this.selectedFund();

    if (this.fundForm.invalid || fund === null) {
      return;
    }

    const value = this.fundForm.getRawValue();

    if (value.fiscalPeriodId === null || value.amount === null || value.sourceAccountId === null) {
      return;
    }

    this.funding.set(true);

    this.pettyCashService
      .fund(
        { fundId: fund.id, fiscalPeriodId: value.fiscalPeriodId, transactionDate: value.transactionDate, amount: value.amount, sourceAccountId: value.sourceAccountId, description: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.fundDialogOpen.set(false);
          this.toastService.success(this.translate.instant('pettyCash.toast.funded'));
          this.fundForm.patchValue({ amount: null });
          this.funding.set(false);
          this.refresh(fund.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.fundFailed'));
          this.funding.set(false);
        },
      });
  }

  protected recordExpense(): void {
    const fund = this.selectedFund();

    if (this.expenseForm.invalid || fund === null) {
      return;
    }

    const value = this.expenseForm.getRawValue();

    if (value.amount === null || value.expenseAccountId === null) {
      return;
    }

    this.recordingExpense.set(true);

    this.pettyCashService
      .recordExpense(
        { fundId: fund.id, transactionDate: value.transactionDate, amount: value.amount, expenseAccountId: value.expenseAccountId, description: value.description || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordExpenseDialogOpen.set(false);
          this.toastService.success(this.translate.instant('pettyCash.toast.expenseRecorded'));
          this.expenseForm.patchValue({ amount: null, description: '' });
          this.recordingExpense.set(false);
          this.refresh(fund.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.expenseFailed'));
          this.recordingExpense.set(false);
        },
      });
  }

  protected replenish(): void {
    const fund = this.selectedFund();

    if (this.replenishForm.invalid || fund === null) {
      return;
    }

    const value = this.replenishForm.getRawValue();

    if (value.fiscalPeriodId === null || value.sourceAccountId === null) {
      return;
    }

    this.replenishing.set(true);

    this.pettyCashService
      .replenish({ fundId: fund.id, fiscalPeriodId: value.fiscalPeriodId, transactionDate: value.transactionDate, sourceAccountId: value.sourceAccountId, description: null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.replenishDialogOpen.set(false);
          this.toastService.success(this.translate.instant('pettyCash.toast.replenished'));
          this.replenishing.set(false);
          this.refresh(fund.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.replenishFailed'));
          this.replenishing.set(false);
        },
      });
  }

  protected async settle(): Promise<void> {
    const fund = this.selectedFund();

    if (this.settleForm.invalid || fund === null) {
      return;
    }

    const value = this.settleForm.getRawValue();

    if (value.fiscalPeriodId === null || value.destinationAccountId === null) {
      return;
    }

    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('pettyCash.confirmSettle.title'),
      message: this.translate.instant('pettyCash.confirmSettle.message', { name: fund.name }),
      confirmLabel: this.translate.instant('pettyCash.settleFund'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.settling.set(true);

    this.pettyCashService
      .settle(
        { fundId: fund.id, fiscalPeriodId: value.fiscalPeriodId, settlementDate: value.settlementDate, destinationAccountId: value.destinationAccountId, description: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.settleDialogOpen.set(false);
          this.toastService.success(this.translate.instant('pettyCash.toast.settled'));
          this.settling.set(false);
          this.loadFunds();
          this.refresh(fund.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.settleFailed'));
          this.settling.set(false);
        },
      });
  }

  /** Later postings carry the new company; what is already posted keeps its own. */
  protected assignCompany(item: PettyCashFund, companyId: string | null): void {
    this.companyService.assign('petty-cash-funds', item.id, companyId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(companyId ? 'pettyCash.toast.companyAssigned' : 'pettyCash.toast.companyCleared'));
        this.loadFunds();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('pettyCash.toast.assignCompanyFailed')),
    });
  }

  private loadFunds(): void {
    this.pettyCashService.list(true).subscribe((funds) => {
      this.funds.set(funds);

      const selected = this.selectedFund();
      if (selected !== null) {
        const refreshed = funds.find((f) => f.id === selected.id) ?? null;
        this.selectedFund.set(refreshed);
      }
    });
  }

  private refresh(fundId: string): void {
    this.pettyCashService.getBalance(fundId).subscribe((result) => this.balance.set(result.balance));

    this.loadingTransactions.set(true);

    this.pettyCashService.listTransactions(fundId).subscribe({
      next: (transactions) => {
        this.transactions.set(transactions);
        this.loadingTransactions.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('pettyCash.toast.loadTransactionsFailed'));
        this.loadingTransactions.set(false);
      },
    });
  }
}
