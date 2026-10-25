import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, localDateKey } from '@greenland/his-shared';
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
import { PettyCashFund, PettyCashTransaction } from './petty-cash.models';
import { PettyCashService } from './petty-cash.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-petty-cash-page',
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

      <div class="pcf-page">
        <header class="pcf-page__header">
          <div>
            <h1>{{ 'pettyCash.title' | translate }}</h1>
            <p class="pcf-page__subtitle" [innerHTML]="'pettyCash.subtitle' | translate"></p>
          </div>
          <p-button [label]="'pettyCash.newFund' | translate" icon="pi pi-plus" (onClick)="createFundDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'pettyCash.newFund' | translate" [modal]="true" [(visible)]="createFundDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="createFund()" class="pcf-page__form">
            <div class="pcf-page__row">
              <label class="pcf-page__field">
                {{ 'common.code' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="PCF1" />
              </label>
              <label class="pcf-page__field">
                {{ 'common.name' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'pettyCash.form.namePlaceholder' | translate" />
              </label>
              <label class="pcf-page__field">
                {{ 'pettyCash.form.custodian' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="custodianName" />
              </label>
            </div>
            <div class="pcf-page__row">
              <label class="pcf-page__field">
                {{ 'pettyCash.form.glAccount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fundAccountId" [options]="cashAccounts()" optionLabel="code" optionValue="id" [placeholder]="'pettyCash.form.selectCashAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="pcf-page__field">
                {{ 'pettyCash.form.imprestAmount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" step="0.01" formControlName="imprestAmount" />
              </label>
            </div>
            <div class="pcf-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" [label]="'pettyCash.form.create' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'pettyCash.listTitle' | translate">
          @if (funds().length === 0) {
            <div class="pcf-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'pettyCash.empty.title' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'pettyCash.empty.subtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="funds()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedFund" (onRowSelect)="onSelectFund($event.data)">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'pettyCash.form.custodian' | translate }}</th>
                  <th>{{ 'pettyCash.form.glAccount' | translate }}</th>
                  <th>{{ 'pettyCash.columns.imprest' | translate }}</th>
                  <th>{{ 'pettyCash.columns.company' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-fund>
                <tr [pSelectableRow]="fund">
                  <td class="pcf-page__code">{{ fund.code }}</td>
                  <td>{{ fund.name }}</td>
                  <td>{{ fund.custodianName }}</td>
                  <td>{{ fund.fundAccountCode }} -- {{ fund.fundAccountName }}</td>
                  <td>{{ fund.imprestAmount | number: '1.2-2' }}</td>
                  <td (click)="$event.stopPropagation()">
                    <p-select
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
                  </td>
                  <td><p-tag [severity]="fund.isActive ? 'success' : 'danger'" [value]="(fund.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td>
                    @if (fund.isActive) {
                      <p-button severity="secondary" [text]="true" [label]="'common.deactivate' | translate" (onClick)="toggleActive(fund)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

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
              <form [formGroup]="fundForm" (ngSubmit)="fund()" class="pcf-page__form">
                <div class="pcf-page__row">
                  <label class="pcf-page__field">
                    {{ 'pettyCash.form.fiscalPeriod' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'pettyCash.form.selectPeriod' | translate" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'common.date' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'common.amount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                  </label>
                </div>
                <label class="pcf-page__field">
                  {{ 'pettyCash.form.sourceAccount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="sourceAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'pettyCash.form.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="funding()" [disabled]="fundForm.invalid" [label]="'pettyCash.fund' | translate" />
                </div>
              </form>
            </p-dialog>

            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.recordExpenseVoucher' | translate" icon="pi pi-plus" (onClick)="recordExpenseDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.recordExpenseVoucher' | translate" [modal]="true" [(visible)]="recordExpenseDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="pcf-page__subtitle">{{ 'pettyCash.expenseHint' | translate }}</p>
              <form [formGroup]="expenseForm" (ngSubmit)="recordExpense()" class="pcf-page__form">
                <div class="pcf-page__row">
                  <label class="pcf-page__field">
                    {{ 'common.date' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'common.amount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'pettyCash.form.expenseAccount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="expenseAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'pettyCash.form.selectAccount' | translate">
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                  </label>
                </div>
                <label class="pcf-page__field">
                  {{ 'common.description' | translate }}
                  <input pInputText formControlName="description" />
                </label>
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="recordingExpense()" [disabled]="expenseForm.invalid" [label]="'pettyCash.recordExpense' | translate" severity="secondary" />
                </div>
              </form>
            </p-dialog>

            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.replenish' | translate" icon="pi pi-plus" (onClick)="replenishDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.replenish' | translate" [modal]="true" [(visible)]="replenishDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="pcf-page__subtitle">{{ 'pettyCash.replenishHint' | translate }}</p>
              <form [formGroup]="replenishForm" (ngSubmit)="replenish()" class="pcf-page__form">
                <div class="pcf-page__row">
                  <label class="pcf-page__field">
                    {{ 'pettyCash.form.fiscalPeriod' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'pettyCash.form.selectPeriod' | translate" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'common.date' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'pettyCash.form.sourceAccount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="sourceAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'pettyCash.form.selectAccount' | translate">
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                  </label>
                </div>
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="replenishing()" [disabled]="replenishForm.invalid" [label]="'pettyCash.replenish' | translate" severity="secondary" />
                </div>
              </form>
            </p-dialog>

            <div class="billing-actions-row">
              <p-button [label]="'pettyCash.settleTitle' | translate" icon="pi pi-plus" (onClick)="settleDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'pettyCash.settleTitle' | translate" [modal]="true" [(visible)]="settleDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="pcf-page__subtitle">{{ 'pettyCash.settleHint' | translate }}</p>
              <form [formGroup]="settleForm" (ngSubmit)="settle()" class="pcf-page__form">
                <div class="pcf-page__row">
                  <label class="pcf-page__field">
                    {{ 'pettyCash.form.fiscalPeriod' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'pettyCash.form.selectPeriod' | translate" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'common.date' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="settlementDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="pcf-page__field">
                    {{ 'pettyCash.form.destinationAccount' | translate }} <span class="pcf-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="destinationAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'pettyCash.form.selectAccount' | translate">
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                  </label>
                </div>
                <div class="pcf-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="settling()" [disabled]="settleForm.invalid" [label]="'pettyCash.settleFund' | translate" severity="danger" />
                </div>
              </form>
            </p-dialog>
          }

          <p-card [header]="'pettyCash.transactionHistory' | translate: { code: selectedFund()!.code }">
            @if (transactions().length === 0) {
              <div class="pcf-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'pettyCash.noTransactions' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="transactions()" [loading]="loadingTransactions()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'pettyCash.columns.number' | translate }}</th>
                    <th>{{ 'common.date' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'common.account' | translate }}</th>
                    <th class="pcf-page__amount-col">{{ 'common.amount' | translate }}</th>
                    <th>{{ 'common.description' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-tx>
                  <tr>
                    <td class="pcf-page__code">{{ tx.number }}</td>
                    <td>{{ tx.transactionDate }}</td>
                    <td><p-tag [severity]="txSeverity(tx.type)" [value]="('pettyCash.txType.' + tx.type) | translate" /></td>
                    <td>{{ tx.expenseAccountCode || tx.counterpartyAccountCode }} -- {{ tx.expenseAccountName || tx.counterpartyAccountName }}</td>
                    <td class="pcf-page__amount-col">{{ tx.amount | number: '1.2-2' }}</td>
                    <td>{{ tx.description || '—' }}</td>
                    <td>
                      @if (tx.type === 'Expense') {
                        @if (tx.isOutstanding) {
                          <p-tag severity="warn" [value]="'pettyCash.outstanding' | translate" />
                        } @else {
                          <p-tag severity="success" [value]="'pettyCash.reimbursed' | translate" />
                        }
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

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

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    custodianName: ['', Validators.required],
    fundAccountId: [null as string | null, Validators.required],
    imprestAmount: [null as number | null, [Validators.required, Validators.min(0)]],
  });

  protected readonly fundForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    sourceAccountId: [null as string | null, Validators.required],
  });

  protected readonly expenseForm = this.formBuilder.nonNullable.group({
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    expenseAccountId: [null as string | null, Validators.required],
    description: [''],
  });

  protected readonly replenishForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    transactionDate: [today(), Validators.required],
    sourceAccountId: [null as string | null, Validators.required],
  });

  protected readonly settleForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    settlementDate: [today(), Validators.required],
    destinationAccountId: [null as string | null, Validators.required],
  });

  constructor() {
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

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected txSeverity(type: PettyCashTransaction['type']): 'success' | 'danger' | 'info' | 'secondary' {
    if (type === 'Funding' || type === 'Replenishment') return 'success';
    if (type === 'Settlement') return 'info';
    return 'secondary';
  }

  protected onSelectFund(fund: PettyCashFund | PettyCashFund[] | undefined): void {
    if (!fund || Array.isArray(fund)) {
      return;
    }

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
