import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, AuthService, ConfirmDialogService, ToastService } from '@greenland/his-shared';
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

const TYPES: { value: TransactionType; label: string; hint: string }[] = [
  { value: 'Sale', label: 'Sale', hint: 'revenue / expense' },
  { value: 'Service', label: 'Service', hint: 'revenue / expense' },
  { value: 'CostRecharge', label: 'Cost recharge', hint: 'revenue or expense / expense' },
  { value: 'Loan', label: 'Loan', hint: 'lender cash / borrower cash' },
  { value: 'Settlement', label: 'Settlement (payment)', hint: 'receiver cash / payer cash' },
];

function today(): string {
  return new Date().toISOString().slice(0, 10);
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ic-page">
        <header class="ic-page__header">
          <div>
            <h1>Intercompany &amp; Consolidation</h1>
            <p class="ic-page__subtitle">
              Record business between group companies once: each company books its own side, tagged with the other as trading partner.
              The reconciliation checks the two sides agree; the consolidation worksheet eliminates them so the group shows only outside business.
              Due From / Due To come from the "IntercompanyTransactionPosted" posting rule.
            </p>
          </div>
        </header>

        <div class="ic-page__period">
          <label class="ic-page__field">
            Fiscal Year
            <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" placeholder="Select fiscal year..." [ngModel]="fiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" />
          </label>
          <label class="ic-page__field">
            Fiscal Period
            <p-select [options]="periods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="periodId()" (ngModelChange)="onPeriodChange($event)" />
          </label>
        </div>

        @if (canWrite()) {
          <div class="billing-actions-row">
            <p-button label="New Intercompany Transaction" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
          </div>
          <p-dialog header="New Intercompany Transaction" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="create()" class="ic-page__form">
              <div class="ic-page__row">
                <label class="ic-page__field">
                  Type <span aria-hidden="true">*</span>
                  <p-select formControlName="type" [options]="types" optionLabel="label" optionValue="value" />
                </label>
                <label class="ic-page__field">
                  {{ isSettlement() ? 'Receiving company (is paid)' : 'Providing company' }} <span aria-hidden="true">*</span>
                  <p-select formControlName="fromCompanyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [filter]="true" filterBy="code,name" placeholder="Select company..." />
                </label>
                <label class="ic-page__field">
                  {{ isSettlement() ? 'Paying company' : 'Receiving company' }} <span aria-hidden="true">*</span>
                  <p-select formControlName="toCompanyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [filter]="true" filterBy="code,name" placeholder="Select company..." />
                </label>
                <label class="ic-page__field">
                  Date <span aria-hidden="true">*</span>
                  <input pInputText type="date" formControlName="transactionDate" />
                </label>
                <label class="ic-page__field">
                  Amount <span aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                </label>
              </div>
              <div class="ic-page__row">
                <label class="ic-page__field">
                  {{ fromAccountLabel() }} <span aria-hidden="true">*</span>
                  <p-select formControlName="fromAccountId" [options]="fromAccountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select account..." />
                </label>
                <label class="ic-page__field">
                  {{ toAccountLabel() }} <span aria-hidden="true">*</span>
                  <p-select formControlName="toAccountId" [options]="toAccountOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select account..." />
                </label>
                <label class="ic-page__field">
                  Description
                  <input pInputText formControlName="description" />
                </label>
              </div>
              <div class="ic-page__actions">
                <p-button type="submit" label="Create Draft" [loading]="creating()" [disabled]="form.invalid || !periodId() || sameCompany()" />
                @if (sameCompany()) {
                  <span class="ic-page__warn">The two companies must differ.</span>
                }
                @if (!periodId()) {
                  <span class="ic-page__muted">Select the fiscal period above first.</span>
                }
              </div>
            </form>
          </p-dialog>
        }

        <p-card header="Transactions">
          @if (transactions().length === 0) {
            <div class="ic-page__empty">No intercompany transactions yet.</div>
          } @else {
            <p-table [value]="transactions()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Type</th>
                  <th>From</th>
                  <th>To</th>
                  <th>Date</th>
                  <th class="ic-page__num">Amount</th>
                  <th>Description</th>
                  <th>Status</th>
                  <th class="ic-page__actions-col">Actions</th>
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
                  <td><p-tag [severity]="statusSeverity(t.status)" [value]="t.status" /></td>
                  <td class="ic-page__actions-col">
                    @if (t.status === 'Draft' && canPost()) {
                      <p-button severity="secondary" [text]="true" label="Post" (onClick)="post(t)" />
                    }
                    @if (t.status === 'Draft' && canWrite()) {
                      <p-button severity="danger" [text]="true" label="Cancel" (onClick)="cancel(t)" />
                    }
                    @if (t.status === 'Posted' && canPost()) {
                      <p-button severity="danger" [text]="true" label="Void" (onClick)="void(t)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (companies().length > 0) {
          <p-card header="Companies">
            <p class="ic-page__subtitle">Each company's own Reporting Currency (spec §44) -- an extra currency its financial statements are also translated into, alongside the group's one shared base currency. No selection means base currency only, as before this existed.</p>
            <p-table [value]="companies()" styleClass="billing-table">
              <ng-template #header>
                <tr><th>Company</th><th>Reporting Currency</th></tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td>{{ c.code }} -- {{ c.name }}</td>
                  <td>
                    <p-select [options]="activeCurrencies()" optionLabel="code" optionValue="code" [showClear]="true" placeholder="(base currency only)"
                      [ngModel]="c.reportingCurrencyCode" (ngModelChange)="setReportingCurrency(c, $event)" [disabled]="!canManageCompanies()"
                      [ariaLabel]="'Reporting currency of ' + c.code" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        }

        @if (warehouses().length > 0 && companies().length > 0) {
          <p-card header="Warehouse Companies">
            <p class="ic-page__subtitle">Which company's books each warehouse's stock is on. Receipts, issues and adjustments posted for the warehouse carry that company, and sales shipping from it must belong to it.</p>
            <p-table [value]="warehouses()" styleClass="billing-table">
              <ng-template #header>
                <tr><th>Warehouse</th><th>Company</th></tr>
              </ng-template>
              <ng-template #body let-w>
                <tr>
                  <td>{{ w.warehouseCode }} -- {{ w.warehouseName }}</td>
                  <td>
                    <p-select [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="(no company)"
                      [ngModel]="w.companyId" (ngModelChange)="assignWarehouse(w, $event)" [disabled]="!canManageCompanies()" [ariaLabel]="'Company of ' + w.warehouseCode" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        }

        @if (reconciliation(); as rec) {
          <p-card header="Intercompany Reconciliation">
            <p class="ic-page__subtitle">Each pair's two sides must cancel: what one company's books say it is owed, the other's must say it owes.</p>
            @if (rec.lines.length === 0) {
              <div class="ic-page__empty">No intercompany balances through this period.</div>
            } @else {
              <p-table [value]="rec.lines" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Pair</th>
                    <th class="ic-page__num">Balance, A side</th>
                    <th class="ic-page__num">Balance, B side</th>
                    <th class="ic-page__num">Difference</th>
                    <th class="ic-page__num">Trading, A side (YTD)</th>
                    <th class="ic-page__num">Trading, B side (YTD)</th>
                    <th class="ic-page__num">Difference</th>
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
          <p-card header="Consolidation Worksheet">
            <p class="ic-page__subtitle">
              Balances are debit-minus-credit since inception. Eliminations reverse every line both of whose companies are in the group.
              @if (c.eliminationsNet !== 0) {
                <span class="ic-page__warn">Eliminations do not net to zero ({{ c.eliminationsNet | number: '1.2-2' }}) -- see the reconciliation.</span>
              }
            </p>

            <p-table [value]="c.summaries" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th></th>
                  <th class="ic-page__num">Revenue (YTD)</th>
                  <th class="ic-page__num">Expenses (YTD)</th>
                  <th class="ic-page__num">Net income</th>
                  <th class="ic-page__num">Assets</th>
                  <th class="ic-page__num">Liabilities</th>
                  <th class="ic-page__num">Equity</th>
                </tr>
              </ng-template>
              <ng-template #body let-s>
                <tr [class.ic-page__total]="s.column === 'CONSOLIDATED'">
                  <td class="ic-page__code">{{ s.column }}</td>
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
                    <th>Account</th>
                    @for (col of c.columns; track col.code) {
                      <th class="ic-page__num" [title]="col.name">{{ col.code }}</th>
                    }
                    <th class="ic-page__num">Eliminations</th>
                    <th class="ic-page__num">Consolidated</th>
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

  protected readonly createDialogOpen = signal(false);
  protected readonly types = TYPES;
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

  protected readonly fromAccountLabel = computed(() =>
    this.isSettlement() ? "Receiving company's cash account" : this.isTrading() ? "Provider's revenue / recovery account" : "Lender's cash account",
  );
  protected readonly toAccountLabel = computed(() =>
    this.isSettlement() ? "Paying company's cash account" : this.isTrading() ? "Receiver's expense account" : "Borrower's cash account",
  );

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
    return TYPES.find((t) => t.value === type)?.label ?? type;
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
          this.toast.success('Intercompany transaction drafted.');
          this.form.reset({ type: v.type, transactionDate: today(), description: '' });
          this.creating.set(false);
          this.loadTransactions();
        },
        error: (err) => {
          this.toast.error(err?.error?.detail ?? 'Failed to draft the transaction.');
          this.creating.set(false);
        },
      });
  }

  protected post(t: IntercompanyTransaction): void {
    this.api.put<void>(`/billing/intercompany/transactions/${t.id}/post`, {}).subscribe({
      next: () => {
        this.toast.success(`${t.number} posted to both companies.`);
        this.refresh();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to post.'),
    });
  }

  protected cancel(t: IntercompanyTransaction): void {
    this.api.put<void>(`/billing/intercompany/transactions/${t.id}/cancel`, {}).subscribe({
      next: () => {
        this.toast.success(`${t.number} cancelled.`);
        this.loadTransactions();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to cancel.'),
    });
  }

  protected async void(t: IntercompanyTransaction): Promise<void> {
    const periodId = this.periodId();

    if (!periodId) {
      this.toast.error('Select the fiscal period to post the reversal into first.');
      return;
    }

    const confirmed = await this.confirm.confirm({
      title: 'Void intercompany transaction',
      message: `Void "${t.number}"? Both companies' sides are reversed.`,
      confirmLabel: 'Void',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.api.put<void>(`/billing/intercompany/transactions/${t.id}/void`, { fiscalPeriodId: periodId, entryDate: today() }).subscribe({
      next: () => {
        this.toast.success(`${t.number} voided.`);
        this.refresh();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to void.'),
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
        this.toast.success(`${c.code} now reports in ${currencyCode ?? 'base currency only'}.`);
        this.loadCompanies();
      },
      error: (err) => {
        this.toast.error(err?.error?.detail ?? 'Failed to set the reporting currency.');
        this.loadCompanies();
      },
    });
  }

  protected assignWarehouse(w: WarehouseCompany, companyId: string | null): void {
    this.companyService.assignWarehouse(w.warehouseId, companyId).subscribe({
      next: () => {
        this.toast.success(`${w.warehouseCode} now ${companyId ? 'belongs to ' + (this.companies().find((c) => c.id === companyId)?.code ?? '') : 'has no company'}.`);
        this.loadWarehouses();
      },
      error: (err) => {
        this.toast.error(err?.error?.detail ?? 'Failed to assign the warehouse.');
        this.loadWarehouses();
      },
    });
  }

  private loadWarehouses(): void {
    this.companyService.warehouses().subscribe({ next: (w) => this.warehouses.set(w), error: () => this.warehouses.set([]) });
  }
}
