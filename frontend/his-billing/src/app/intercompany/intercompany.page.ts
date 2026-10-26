import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ApiClient, AppShellLayoutComponent, AuthService, ConfirmDialogService, DataTableCellDirective, DataTableComponent, ToastService, localDateKey,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService, WarehouseCompany } from '../shared/company.service';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';

type TransactionType = 'Sale' | 'Service' | 'CostRecharge' | 'Loan' | 'Settlement';
type TransactionStatus = 'Draft' | 'Posted' | 'Voided' | 'Cancelled';

interface IntercompanyTransaction {
  id: string;
  number: string;
  type: TransactionType;
  fromCompanyId: string;
  fromCompanyCode: string;
  toCompanyId: string;
  toCompanyCode: string;
  transactionDate: string;
  fiscalPeriodId: string;
  amount: number;
  description: string | null;
  status: TransactionStatus;
  journalEntryId: string | null;
}

interface ReconciliationLine {
  companyA: string;
  companyB: string;
  balanceSheetA: number;
  balanceSheetB: number;
  balanceSheetDifference: number;
  profitAndLossA: number;
  profitAndLossB: number;
  profitAndLossDifference: number;
}

interface Reconciliation {
  lines: ReconciliationLine[];
  totalDifference: number;
}

interface ConsolidationLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  balances: number[];
  eliminations: number;
  consolidated: number;
}

interface ConsolidationSummary {
  column: string;
  revenue: number;
  expenses: number;
  netIncome: number;
  assets: number;
  liabilities: number;
  equity: number;
}

interface Consolidation {
  columns: { companyId: string | null; code: string; name: string }[];
  lines: ConsolidationLine[];
  summaries: ConsolidationSummary[];
  eliminationsNet: number;
}

const TYPES: { value: TransactionType; labelKey: string; hintKey: string }[] = [
  { value: 'Sale', labelKey: 'intercompany.type.Sale', hintKey: 'intercompany.typeHint.trading' },
  { value: 'Service', labelKey: 'intercompany.type.Service', hintKey: 'intercompany.typeHint.trading' },
  { value: 'CostRecharge', labelKey: 'intercompany.type.CostRecharge', hintKey: 'intercompany.typeHint.costRecharge' },
  { value: 'Loan', labelKey: 'intercompany.type.Loan', hintKey: 'intercompany.typeHint.loan' },
  { value: 'Settlement', labelKey: 'intercompany.type.Settlement', hintKey: 'intercompany.typeHint.settlement' },
];

function today(): string {
  return localDateKey();
}

/**
 * Transactions between group companies, their reconciliation and the consolidation worksheet (spec §49-50). Each
 * transaction posts one entry balanced for each company, tagged with the other as trading partner; consolidation
 * eliminates those tagged lines so the group shows only business with the outside world.
 */
@Component({
  selector: 'his-billing-intercompany-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputTextModule,
    ReactiveFormsModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ic-page">
        <header class="ic-page__header">
          <div>
            <h1>{{ 'intercompany.title' | translate }}</h1>
            <p class="ic-page__subtitle">{{ 'intercompany.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="ic-page__period">
          <label class="ic-page__field">
            {{ 'intercompany.fiscalYear' | translate }}
            <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'intercompany.selectFiscalYear' | translate" [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" />
          </label>
          <label class="ic-page__field">
            {{ 'intercompany.fiscalPeriod' | translate }}
            <p-select [options]="periods()" optionLabel="name" optionValue="id" [placeholder]="'intercompany.selectPeriod' | translate" [ngModel]="periodId()" (ngModelChange)="onPeriodChange($event)" />
          </label>
        </div>

        @if (canWrite()) {
          <div class="billing-actions-row">
            <p-button [label]="'intercompany.newTransaction' | translate" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'intercompany.newTransaction' | translate" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="create()" class="ic-page__form">
              <div class="ic-page__row">
                <label class="ic-page__field">
                  {{ 'common.type' | translate }} <span aria-hidden="true">*</span>
                  <p-select formControlName="type" [options]="types()" optionLabel="label" optionValue="value" />
                </label>
                <label class="ic-page__field">
                  {{ (isSettlement() ? 'intercompany.form.receivingCompanyPaid' : 'intercompany.form.providingCompany') | translate }} <span aria-hidden="true">*</span>
                  <p-select formControlName="fromCompanyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [filter]="true" filterBy="code,name" [placeholder]="'intercompany.form.selectCompany' | translate" />
                </label>
                <label class="ic-page__field">
                  {{ (isSettlement() ? 'intercompany.form.payingCompany' : 'intercompany.form.receivingCompany') | translate }} <span aria-hidden="true">*</span>
                  <p-select formControlName="toCompanyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [filter]="true" filterBy="code,name" [placeholder]="'intercompany.form.selectCompany' | translate" />
                </label>
                <label class="ic-page__field">
                  {{ 'common.date' | translate }} <span aria-hidden="true">*</span>
                  <input pInputText type="date" formControlName="transactionDate" />
                </label>
                <label class="ic-page__field">
                  {{ 'common.amount' | translate }} <span aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="ic-page__row">
                <label class="ic-page__field">
                  {{ fromAccountLabel() }} <span aria-hidden="true">*</span>
                  <p-select formControlName="fromAccountId" [options]="fromAccountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'intercompany.form.selectAccount' | translate" />
                </label>
                <label class="ic-page__field">
                  {{ toAccountLabel() }} <span aria-hidden="true">*</span>
                  <p-select formControlName="toAccountId" [options]="toAccountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'intercompany.form.selectAccount' | translate" />
                </label>
                <label class="ic-page__field">
                  {{ 'common.description' | translate }}
                  <input pInputText formControlName="description" />
                </label>
              </div>
              <div class="ic-page__actions">
                <p-button type="submit" [label]="'intercompany.form.createDraft' | translate" [loading]="creating()" [disabled]="form.invalid || !periodId() || sameCompany()" />
                @if (sameCompany()) {
                  <span class="ic-page__warn">{{ 'intercompany.form.sameCompany' | translate }}</span>
                }
                @if (!periodId()) {
                  <span class="ic-page__muted">{{ 'intercompany.form.selectPeriodFirst' | translate }}</span>
                }
              </div>
            </form>
          </p-dialog>
        }

        <p-card [header]="'intercompany.transactions' | translate">
          @if (transactions().length === 0) {
            <div class="ic-page__empty">{{ 'intercompany.noTransactions' | translate }}</div>
          } @else {
            <gl-data-table [items]="transactions()" [columns]="transactionColumns()" [lazy]="false" [rowKey]="'id'" [rowActions]="transactionRowActions()">
              <ng-template glCell="amount" let-t>{{ t.amount | number: '1.2-2' }}</ng-template>
              <ng-template glCell="status" let-t>
                <p-tag [severity]="statusSeverity(t.status)" [value]="('intercompany.status.' + t.status) | translate" />
              </ng-template>
            </gl-data-table>
          }
        </p-card>

        @if (companies().length > 0) {
          <p-card [header]="'intercompany.companies.title' | translate">
            <p class="ic-page__subtitle">{{ 'intercompany.companies.hint' | translate }}</p>
            <gl-data-table [items]="companies()" [columns]="companyColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="reportingCurrency" let-c>
                <p-select [options]="activeCurrencies()" optionLabel="code" optionValue="code" [showClear]="true" [placeholder]="'intercompany.companies.baseCurrencyOnly' | translate"
                  [ngModel]="c.reportingCurrencyCode" (ngModelChange)="setReportingCurrency(c, $event)" [disabled]="!canManageCompanies()"
                  [ngModelOptions]="{ standalone: true }"
                  [ariaLabel]="'intercompany.companies.reportingCurrencyOf' | translate: { code: c.code }" />
              </ng-template>
            </gl-data-table>
          </p-card>
        }

        @if (warehouses().length > 0 && companies().length > 0) {
          <p-card [header]="'intercompany.warehouses.title' | translate">
            <p class="ic-page__subtitle">{{ 'intercompany.warehouses.hint' | translate }}</p>
            <gl-data-table [items]="warehouses()" [columns]="warehouseColumns()" [lazy]="false" [rowKey]="'warehouseId'">
              <ng-template glCell="company" let-w>
                <p-select [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'intercompany.warehouses.noCompany' | translate"
                  [ngModel]="w.companyId" (ngModelChange)="assignWarehouse(w, $event)" [disabled]="!canManageCompanies()"
                  [ngModelOptions]="{ standalone: true }"
                  [ariaLabel]="'intercompany.warehouses.companyOf' | translate: { code: w.warehouseCode }" />
              </ng-template>
            </gl-data-table>
          </p-card>
        }

        @if (reconciliation(); as rec) {
          <p-card [header]="'intercompany.reconciliation.title' | translate">
            <p class="ic-page__subtitle">{{ 'intercompany.reconciliation.hint' | translate }}</p>
            @if (rec.lines.length === 0) {
              <div class="ic-page__empty">{{ 'intercompany.reconciliation.empty' | translate }}</div>
            } @else {
              <gl-data-table [items]="rec.lines" [columns]="reconciliationColumns()" [lazy]="false" [rowKey]="'companyA'">
                <ng-template glCell="balanceSheetA" let-l>{{ l.balanceSheetA | number: '1.2-2' }}</ng-template>
                <ng-template glCell="balanceSheetB" let-l>{{ l.balanceSheetB | number: '1.2-2' }}</ng-template>
                <ng-template glCell="balanceSheetDifference" let-l>
                  <span [class.ic-page__warn]="l.balanceSheetDifference !== 0">{{ l.balanceSheetDifference | number: '1.2-2' }}</span>
                </ng-template>
                <ng-template glCell="profitAndLossA" let-l>{{ l.profitAndLossA | number: '1.2-2' }}</ng-template>
                <ng-template glCell="profitAndLossB" let-l>{{ l.profitAndLossB | number: '1.2-2' }}</ng-template>
                <ng-template glCell="profitAndLossDifference" let-l>
                  <span [class.ic-page__warn]="l.profitAndLossDifference !== 0">{{ l.profitAndLossDifference | number: '1.2-2' }}</span>
                </ng-template>
              </gl-data-table>
            }
          </p-card>
        }

        @if (consolidation(); as c) {
          <p-card [header]="'intercompany.worksheet.title' | translate">
            <p class="ic-page__subtitle">
              {{ 'intercompany.worksheet.hint' | translate }}
              @if (c.eliminationsNet !== 0) {
                <span class="ic-page__warn">{{ 'intercompany.worksheet.eliminationsNotZero' | translate: { amount: (c.eliminationsNet | number: '1.2-2') } }}</span>
              }
            </p>

            <gl-data-table [items]="c.summaries" [columns]="consolidationColumns()" [lazy]="false" [rowKey]="'column'" [rowClass]="consolidationRowClass">
              <ng-template glCell="column" let-s>{{ consolidationColumnLabel(s.column) }}</ng-template>
              <ng-template glCell="revenue" let-s>{{ s.revenue | number: '1.2-2' }}</ng-template>
              <ng-template glCell="expenses" let-s>{{ s.expenses | number: '1.2-2' }}</ng-template>
              <ng-template glCell="netIncome" let-s>{{ s.netIncome | number: '1.2-2' }}</ng-template>
              <ng-template glCell="assets" let-s>{{ s.assets | number: '1.2-2' }}</ng-template>
              <ng-template glCell="liabilities" let-s>{{ s.liabilities | number: '1.2-2' }}</ng-template>
              <ng-template glCell="equity" let-s>{{ s.equity | number: '1.2-2' }}</ng-template>
            </gl-data-table>

            <div class="ic-page__scroll">
              <table class="ic-page__worksheet">
                <thead>
                  <tr>
                    <th>{{ 'common.account' | translate }}</th>
                    @for (col of c.columns; track col.code) {
                      <th class="ic-page__num" [title]="col.name">{{ col.code }}</th>
                    }
                    <th class="ic-page__num">{{ 'intercompany.worksheet.eliminations' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.worksheet.consolidated' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of c.lines; track line.accountId) {
                    <tr>
                      <td>{{ line.accountCode }} -- {{ line.accountName }}</td>
                      @for (b of line.balances; track $index) {
                        <td class="ic-page__num">{{ b | number: '1.2-2' }}</td>
                      }
                      <td class="ic-page__num">{{ line.eliminations | number: '1.2-2' }}</td>
                      <td class="ic-page__num ic-page__total">{{ line.consolidated | number: '1.2-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './intercompany.page.scss',
})
export class IntercompanyPage {
  private readonly api = inject(ApiClient);
  private readonly toast = inject(ToastService);
  private readonly auth = inject(AuthService);
  private readonly companyService = inject(CompanyService);
  private readonly currencyService = inject(CurrencyService);
  private readonly confirm = inject(ConfirmDialogService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly createDialogOpen = signal(false);
  protected readonly types = computed(() => {
    // Reading currentLang() re-runs this on a language switch.
    this.translate.currentLang();
    return TYPES.map((t) => ({ value: t.value, label: this.translate.instant(t.labelKey), hint: this.translate.instant(t.hintKey) }));
  });
  protected readonly companies = signal<Company[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly activeCurrencies = computed(() => this.currencies().filter((c) => c.isActive));
  protected readonly warehouses = signal<WarehouseCompany[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly periods = signal<FiscalPeriod[]>([]);
  protected readonly fiscalYearId = signal<string | null>(null);
  protected readonly periodId = signal<string | null>(null);
  protected readonly transactions = signal<IntercompanyTransaction[]>([]);
  protected readonly reconciliation = signal<Reconciliation | null>(null);
  protected readonly consolidation = signal<Consolidation | null>(null);
  protected readonly creating = signal(false);

  protected readonly canWrite = computed(() => this.has('billing:intercompany:write'));
  protected readonly canPost = computed(() => this.has('billing:intercompany:post'));
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));

  protected readonly transactionColumns = computed<DataTableColumn<IntercompanyTransaction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('intercompany.columns.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.typeLabel(row.type) },
      { key: 'fromCompanyCode', header: this.translate.instant('common.from'), cell: (row) => row.fromCompanyCode },
      { key: 'toCompanyCode', header: this.translate.instant('common.to'), cell: (row) => row.toCompanyCode },
      { key: 'transactionDate', header: this.translate.instant('common.date'), cell: (row) => row.transactionDate },
      { key: 'amount', header: this.translate.instant('common.amount'), exportable: false },
      { key: 'description', header: this.translate.instant('common.description'), cell: (row) => row.description ?? '' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly transactionRowActions = computed<DataTableRowAction<IntercompanyTransaction>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.post'),
        severity: 'secondary' as const,
        visible: (row: IntercompanyTransaction) => row.status === 'Draft' && this.canPost(),
        onClick: (row: IntercompanyTransaction) => this.post(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.cancel'),
        severity: 'danger' as const,
        visible: (row: IntercompanyTransaction) => row.status === 'Draft' && this.canWrite(),
        onClick: (row: IntercompanyTransaction) => this.cancel(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.void'),
        severity: 'danger' as const,
        visible: (row: IntercompanyTransaction) => row.status === 'Posted' && this.canPost(),
        onClick: (row: IntercompanyTransaction) => this.void(row),
      },
    ];
  });

  protected readonly companyColumns = computed<DataTableColumn<Company>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'company', header: this.translate.instant('intercompany.companies.company'), alwaysVisible: true, cell: (row) => `${row.code} -- ${row.name}` },
      { key: 'reportingCurrency', header: this.translate.instant('intercompany.companies.reportingCurrency'), exportable: false },
    ];
  });

  protected readonly warehouseColumns = computed<DataTableColumn<WarehouseCompany>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'warehouse', header: this.translate.instant('intercompany.warehouses.warehouse'), alwaysVisible: true, cell: (row) => `${row.warehouseCode} -- ${row.warehouseName}` },
      { key: 'company', header: this.translate.instant('intercompany.companies.company'), exportable: false },
    ];
  });

  protected readonly reconciliationColumns = computed<DataTableColumn<ReconciliationLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'pair', header: this.translate.instant('intercompany.reconciliation.pair'), alwaysVisible: true, cell: (row) => `${row.companyA} ↔ ${row.companyB}` },
      { key: 'balanceSheetA', header: this.translate.instant('intercompany.reconciliation.balanceA'), exportable: false },
      { key: 'balanceSheetB', header: this.translate.instant('intercompany.reconciliation.balanceB'), exportable: false },
      { key: 'balanceSheetDifference', header: this.translate.instant('intercompany.reconciliation.difference'), exportable: false },
      { key: 'profitAndLossA', header: this.translate.instant('intercompany.reconciliation.tradingA'), exportable: false },
      { key: 'profitAndLossB', header: this.translate.instant('intercompany.reconciliation.tradingB'), exportable: false },
      { key: 'profitAndLossDifference', header: this.translate.instant('intercompany.reconciliation.difference'), exportable: false },
    ];
  });

  protected readonly consolidationColumns = computed<DataTableColumn<ConsolidationSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'column', header: '', alwaysVisible: true, exportable: false },
      { key: 'revenue', header: this.translate.instant('intercompany.worksheet.revenueYtd'), exportable: false },
      { key: 'expenses', header: this.translate.instant('intercompany.worksheet.expensesYtd'), exportable: false },
      { key: 'netIncome', header: this.translate.instant('intercompany.worksheet.netIncome'), exportable: false },
      { key: 'assets', header: this.translate.instant('intercompany.worksheet.assets'), exportable: false },
      { key: 'liabilities', header: this.translate.instant('intercompany.worksheet.liabilities'), exportable: false },
      { key: 'equity', header: this.translate.instant('intercompany.worksheet.equity'), exportable: false },
    ];
  });

  protected readonly consolidationRowClass = (row: ConsolidationSummary): string => (row.column === 'CONSOLIDATED' ? 'ic-page__total' : '');

  protected consolidationColumnLabel(column: string): string {
    if (column === 'CONSOLIDATED') return this.translate.instant('intercompany.worksheet.consolidated');
    if (column === 'ELIMINATIONS') return this.translate.instant('intercompany.worksheet.eliminations');
    return column;
  }

  protected readonly form = this.formBuilder.nonNullable.group({
    type: ['Service' as TransactionType, Validators.required],
    fromCompanyId: [null as string | null, Validators.required],
    toCompanyId: [null as string | null, Validators.required],
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    fromAccountId: [null as string | null, Validators.required],
    toAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  private readonly formValue = signal(this.form.getRawValue());

  protected readonly isSettlement = computed(() => this.formValue().type === 'Settlement');
  private readonly isTrading = computed(() => ['Sale', 'Service', 'CostRecharge'].includes(this.formValue().type));
  protected readonly sameCompany = computed(() => {
    const v = this.formValue();
    return v.fromCompanyId !== null && v.fromCompanyId === v.toCompanyId;
  });

  /** Trading posts to revenue/expense on both sides; a loan or settlement moves cash, a balance-sheet account. */
  private readonly sideAccounts = computed(() =>
    this.accounts()
      .filter((a) => a.isPostingAccount && a.isActive)
      .filter((a) => (this.isTrading() ? a.type === 'Revenue' || a.type === 'Expense' : a.type !== 'Revenue' && a.type !== 'Expense'))
      .map((a) => ({ id: a.id, label: `${a.code} -- ${a.name}` })),
  );
  protected readonly fromAccountOptions = this.sideAccounts;
  protected readonly toAccountOptions = this.sideAccounts;

  protected readonly fromAccountLabel = computed(() => {
    this.translate.currentLang();
    return this.translate.instant(
      this.isSettlement()
        ? 'intercompany.form.receivingCashAccount'
        : this.isTrading()
          ? 'intercompany.form.providerRevenueAccount'
          : 'intercompany.form.lenderCashAccount',
    );
  });
  protected readonly toAccountLabel = computed(() => {
    this.translate.currentLang();
    return this.translate.instant(
      this.isSettlement() ? 'intercompany.form.payingCashAccount' : this.isTrading() ? 'intercompany.form.receiverExpenseAccount' : 'intercompany.form.borrowerCashAccount',
    );
  });

  constructor() {
    this.form.valueChanges.subscribe(() => this.formValue.set(this.form.getRawValue()));
    this.form.controls.type.valueChanges.subscribe(() => this.form.patchValue({ fromAccountId: null, toAccountId: null }));
    this.loadCompanies();
    this.currencyService.list().subscribe((currencies) => this.currencies.set(currencies));
    this.loadWarehouses();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.loadTransactions();
  }

  protected typeLabel(type: TransactionType): string {
    const found = TYPES.find((t) => t.value === type);
    return found ? this.translate.instant(found.labelKey) : type;
  }

  protected statusSeverity(status: TransactionStatus): 'secondary' | 'success' | 'danger' | 'warn' {
    if (status === 'Draft') return 'secondary';
    if (status === 'Posted') return 'success';
    return 'danger';
  }

  protected onFiscalYearChange(id: string | null): void {
    this.fiscalYearId.set(id);
    this.onPeriodChange(null);
    this.periods.set([]);

    if (id) {
      this.fiscalYearService.listPeriods(id).subscribe((periods) => this.periods.set(periods));
    }
  }

  protected onPeriodChange(id: string | null): void {
    this.periodId.set(id);
    this.loadReports();
  }

  protected create(): void {
    const periodId = this.periodId();
    const v = this.form.getRawValue();

    if (this.form.invalid || !periodId || this.sameCompany()) {
      return;
    }

    this.creating.set(true);
    this.api
      .post<{ id: string }>(
        '/billing/intercompany/transactions',
        {
          type: v.type,
          fromCompanyId: v.fromCompanyId,
          toCompanyId: v.toCompanyId,
          transactionDate: v.transactionDate,
          fiscalPeriodId: periodId,
          amount: Number(v.amount),
          fromAccountId: v.fromAccountId,
          toAccountId: v.toAccountId,
          description: v.description || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createDialogOpen.set(false);
          this.toast.success(this.translate.instant('intercompany.toast.drafted'));
          this.form.reset({ type: v.type, transactionDate: today(), description: '' });
          this.creating.set(false);
          this.loadTransactions();
        },
        error: (err) => {
          this.toast.error(err?.error?.detail ?? this.translate.instant('intercompany.toast.draftFailed'));
          this.creating.set(false);
        },
      });
  }

  protected post(t: IntercompanyTransaction): void {
    this.api.put<void>(`/billing/intercompany/transactions/${t.id}/post`, {}).subscribe({
      next: () => {
        this.toast.success(this.translate.instant('intercompany.toast.posted', { number: t.number }));
        this.refresh();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('intercompany.toast.postFailed')),
    });
  }

  protected cancel(t: IntercompanyTransaction): void {
    this.api.put<void>(`/billing/intercompany/transactions/${t.id}/cancel`, {}).subscribe({
      next: () => {
        this.toast.success(this.translate.instant('intercompany.toast.cancelled', { number: t.number }));
        this.loadTransactions();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('intercompany.toast.cancelFailed')),
    });
  }

  protected async void(t: IntercompanyTransaction): Promise<void> {
    const periodId = this.periodId();

    if (!periodId) {
      this.toast.error(this.translate.instant('intercompany.toast.selectPeriodForReversal'));
      return;
    }

    const confirmed = await this.confirm.confirm({
      title: this.translate.instant('intercompany.confirmVoid.title'),
      message: this.translate.instant('intercompany.confirmVoid.message', { number: t.number }),
      confirmLabel: this.translate.instant('common.void'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.api.put<void>(`/billing/intercompany/transactions/${t.id}/void`, { fiscalPeriodId: periodId, entryDate: today() }).subscribe({
      next: () => {
        this.toast.success(this.translate.instant('intercompany.toast.voided', { number: t.number }));
        this.refresh();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('intercompany.toast.voidFailed')),
    });
  }

  private refresh(): void {
    this.loadTransactions();
    this.loadReports();
  }

  private loadTransactions(): void {
    this.api.get<IntercompanyTransaction[]>('/billing/intercompany/transactions').subscribe((rows) => this.transactions.set(rows));
  }

  private loadReports(): void {
    const periodId = this.periodId();

    if (!periodId) {
      this.reconciliation.set(null);
      this.consolidation.set(null);
      return;
    }

    this.api.get<Reconciliation>('/billing/intercompany/reconciliation', { fiscalPeriodId: periodId }).subscribe((r) => this.reconciliation.set(r));
    this.api.get<Consolidation>('/billing/intercompany/consolidation', { fiscalPeriodId: periodId }).subscribe((c) => this.consolidation.set(c));
  }

  private has(code: string): boolean {
    return this.auth.currentUser()?.permissions.includes(code) ?? false;
  }

  protected canManageCompanies(): boolean {
    return this.auth.currentUser()?.permissions.includes('billing:companies:write') ?? false;
  }

  private loadCompanies(): void {
    this.companyService.list(true).subscribe({ next: (companies) => this.companies.set(companies), error: () => this.companies.set([]) });
  }

  protected setReportingCurrency(c: Company, currencyCode: string | null): void {
    this.companyService.setReportingCurrency(c.id, currencyCode).subscribe({
      next: () => {
        this.toast.success(
          currencyCode
            ? this.translate.instant('intercompany.toast.reportsIn', { code: c.code, currency: currencyCode })
            : this.translate.instant('intercompany.toast.reportsInBaseOnly', { code: c.code }),
        );
        this.loadCompanies();
      },
      error: (err) => {
        this.toast.error(err?.error?.detail ?? this.translate.instant('intercompany.toast.reportingCurrencyFailed'));
        this.loadCompanies();
      },
    });
  }

  protected assignWarehouse(w: WarehouseCompany, companyId: string | null): void {
    this.companyService.assignWarehouse(w.warehouseId, companyId).subscribe({
      next: () => {
        this.toast.success(
          companyId
            ? this.translate.instant('intercompany.toast.warehouseBelongsTo', {
                warehouse: w.warehouseCode,
                company: this.companies().find((c) => c.id === companyId)?.code ?? '',
              })
            : this.translate.instant('intercompany.toast.warehouseNoCompany', { warehouse: w.warehouseCode }),
        );
        this.loadWarehouses();
      },
      error: (err) => {
        this.toast.error(err?.error?.detail ?? this.translate.instant('intercompany.toast.assignWarehouseFailed'));
        this.loadWarehouses();
      },
    });
  }

  private loadWarehouses(): void {
    this.companyService.warehouses().subscribe({ next: (w) => this.warehouses.set(w), error: () => this.warehouses.set([]) });
  }
}
