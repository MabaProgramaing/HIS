import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, AuthService, ConfirmDialogService, ToastService, localDateKey } from '@greenland/his-shared';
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
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputTextModule,
    ReactiveFormsModule,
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
            <p-table [value]="transactions()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'intercompany.columns.number' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'common.from' | translate }}</th>
                  <th>{{ 'common.to' | translate }}</th>
                  <th>{{ 'common.date' | translate }}</th>
                  <th class="ic-page__num">{{ 'common.amount' | translate }}</th>
                  <th>{{ 'common.description' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="ic-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-t>
                <tr>
                  <td class="ic-page__code">{{ t.number }}</td>
                  <td>{{ typeLabel(t.type) }}</td>
                  <td>{{ t.fromCompanyCode }}</td>
                  <td>{{ t.toCompanyCode }}</td>
                  <td>{{ t.transactionDate }}</td>
                  <td class="ic-page__num">{{ t.amount | number: '1.2-2' }}</td>
                  <td>{{ t.description }}</td>
                  <td><p-tag [severity]="statusSeverity(t.status)" [value]="('intercompany.status.' + t.status) | translate" /></td>
                  <td class="ic-page__actions-col">
                    @if (t.status === 'Draft' && canPost()) {
                      <p-button severity="secondary" [text]="true" [label]="'common.post' | translate" (onClick)="post(t)" />
                    }
                    @if (t.status === 'Draft' && canWrite()) {
                      <p-button severity="danger" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancel(t)" />
                    }
                    @if (t.status === 'Posted' && canPost()) {
                      <p-button severity="danger" [text]="true" [label]="'common.void' | translate" (onClick)="void(t)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (companies().length > 0) {
          <p-card [header]="'intercompany.companies.title' | translate">
            <p class="ic-page__subtitle">{{ 'intercompany.companies.hint' | translate }}</p>
            <p-table [value]="companies()" styleClass="billing-table">
              <ng-template #header>
                <tr><th>{{ 'intercompany.companies.company' | translate }}</th><th>{{ 'intercompany.companies.reportingCurrency' | translate }}</th></tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td>{{ c.code }} -- {{ c.name }}</td>
                  <td>
                    <p-select [options]="activeCurrencies()" optionLabel="code" optionValue="code" [showClear]="true" [placeholder]="'intercompany.companies.baseCurrencyOnly' | translate"
                      [ngModel]="c.reportingCurrencyCode" (ngModelChange)="setReportingCurrency(c, $event)" [disabled]="!canManageCompanies()"
                      [ariaLabel]="'intercompany.companies.reportingCurrencyOf' | translate: { code: c.code }" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        }

        @if (warehouses().length > 0 && companies().length > 0) {
          <p-card [header]="'intercompany.warehouses.title' | translate">
            <p class="ic-page__subtitle">{{ 'intercompany.warehouses.hint' | translate }}</p>
            <p-table [value]="warehouses()" styleClass="billing-table">
              <ng-template #header>
                <tr><th>{{ 'intercompany.warehouses.warehouse' | translate }}</th><th>{{ 'intercompany.companies.company' | translate }}</th></tr>
              </ng-template>
              <ng-template #body let-w>
                <tr>
                  <td>{{ w.warehouseCode }} -- {{ w.warehouseName }}</td>
                  <td>
                    <p-select [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'intercompany.warehouses.noCompany' | translate"
                      [ngModel]="w.companyId" (ngModelChange)="assignWarehouse(w, $event)" [disabled]="!canManageCompanies()" [ariaLabel]="'intercompany.warehouses.companyOf' | translate: { code: w.warehouseCode }" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        }

        @if (reconciliation(); as rec) {
          <p-card [header]="'intercompany.reconciliation.title' | translate">
            <p class="ic-page__subtitle">{{ 'intercompany.reconciliation.hint' | translate }}</p>
            @if (rec.lines.length === 0) {
              <div class="ic-page__empty">{{ 'intercompany.reconciliation.empty' | translate }}</div>
            } @else {
              <p-table [value]="rec.lines" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'intercompany.reconciliation.pair' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.reconciliation.balanceA' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.reconciliation.balanceB' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.reconciliation.difference' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.reconciliation.tradingA' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.reconciliation.tradingB' | translate }}</th>
                    <th class="ic-page__num">{{ 'intercompany.reconciliation.difference' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-l>
                  <tr>
                    <td>{{ l.companyA }} ↔ {{ l.companyB }}</td>
                    <td class="ic-page__num">{{ l.balanceSheetA | number: '1.2-2' }}</td>
                    <td class="ic-page__num">{{ l.balanceSheetB | number: '1.2-2' }}</td>
                    <td class="ic-page__num" [class.ic-page__warn]="l.balanceSheetDifference !== 0">{{ l.balanceSheetDifference | number: '1.2-2' }}</td>
                    <td class="ic-page__num">{{ l.profitAndLossA | number: '1.2-2' }}</td>
                    <td class="ic-page__num">{{ l.profitAndLossB | number: '1.2-2' }}</td>
                    <td class="ic-page__num" [class.ic-page__warn]="l.profitAndLossDifference !== 0">{{ l.profitAndLossDifference | number: '1.2-2' }}</td>
                  </tr>
                </ng-template>
              </p-table>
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

            <p-table [value]="c.summaries" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th></th>
                  <th class="ic-page__num">{{ 'intercompany.worksheet.revenueYtd' | translate }}</th>
                  <th class="ic-page__num">{{ 'intercompany.worksheet.expensesYtd' | translate }}</th>
                  <th class="ic-page__num">{{ 'intercompany.worksheet.netIncome' | translate }}</th>
                  <th class="ic-page__num">{{ 'intercompany.worksheet.assets' | translate }}</th>
                  <th class="ic-page__num">{{ 'intercompany.worksheet.liabilities' | translate }}</th>
                  <th class="ic-page__num">{{ 'intercompany.worksheet.equity' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-s>
                <tr [class.ic-page__total]="s.column === 'CONSOLIDATED'">
                  <td class="ic-page__code">{{ s.column === 'CONSOLIDATED' ? ('intercompany.worksheet.consolidated' | translate) : s.column === 'ELIMINATIONS' ? ('intercompany.worksheet.eliminations' | translate) : s.column }}</td>
                  <td class="ic-page__num">{{ s.revenue | number: '1.2-2' }}</td>
                  <td class="ic-page__num">{{ s.expenses | number: '1.2-2' }}</td>
                  <td class="ic-page__num">{{ s.netIncome | number: '1.2-2' }}</td>
                  <td class="ic-page__num">{{ s.assets | number: '1.2-2' }}</td>
                  <td class="ic-page__num">{{ s.liabilities | number: '1.2-2' }}</td>
                  <td class="ic-page__num">{{ s.equity | number: '1.2-2' }}</td>
                </tr>
              </ng-template>
            </p-table>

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
