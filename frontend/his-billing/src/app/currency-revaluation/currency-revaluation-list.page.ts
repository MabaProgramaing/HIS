import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService, localDateKey, type DataTableColumn,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CurrencyRevaluation } from './currency-revaluation.models';
import { CurrencyRevaluationService } from './currency-revaluation.service';
import { Company, CompanyService } from '../shared/company.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-currency-revaluation-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [DecimalPipe],
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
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

      <div class="reval-page">
        <div class="reval-page__grid">
          <p-dialog [header]="'currencyRevaluation.runRevaluation' | translate" [modal]="true" [(visible)]="runDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="run()" class="reval-page__form">
              <label class="reval-page__field">
                {{ 'common.account' | translate }} <span class="reval-page__required" aria-hidden="true">*</span>
                <p-select formControlName="accountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'currencyRevaluation.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="reval-page__field">
                {{ 'common.currency' | translate }} <span class="reval-page__required" aria-hidden="true">*</span>
                <p-select formControlName="currencyCode" [options]="nonBaseCurrencies()" optionLabel="code" optionValue="code" [placeholder]="'currencyRevaluation.selectCurrency' | translate" />
              </label>
              <label class="reval-page__field">
                {{ 'currencyRevaluation.fiscalPeriod' | translate }} <span class="reval-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'currencyRevaluation.selectPeriod' | translate" />
              </label>
              <label class="reval-page__field">
                {{ 'currencyRevaluation.periodEndDate' | translate }} <span class="reval-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="periodEndDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="reval-page__field">
                {{ 'currencyRevaluation.gainAccount' | translate }} <span class="reval-page__required" aria-hidden="true">*</span>
                <p-select formControlName="gainAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'currencyRevaluation.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="reval-page__field">
                {{ 'currencyRevaluation.lossAccount' | translate }} <span class="reval-page__required" aria-hidden="true">*</span>
                <p-select formControlName="lossAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'currencyRevaluation.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              @if (companies().length > 0) {
                <label class="reval-page__field">
                  {{ 'currencyRevaluation.company' | translate }}
                  <p-select formControlName="companyId" [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'currencyRevaluation.wholeAccount' | translate" />
                </label>
              }
              <div class="reval-page__form-actions">
                <p-button type="submit" [loading]="running()" [disabled]="form.invalid" [label]="'currencyRevaluation.runRevaluation' | translate" />
              </div>
            </form>
          </p-dialog>

          <gl-data-table
            [items]="revaluations()"
            [columns]="columns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'currencyRevaluation.title' | translate"
            [description]="'currencyRevaluation.subtitle' | translate"
          >
            <p-button toolbar-actions [label]="'currencyRevaluation.runRevaluation' | translate" icon="pi pi-plus" (onClick)="runDialogOpen.set(true)" />
            <ng-template glCell="adjustment" let-revaluation>
              <p-tag
                [severity]="revaluation.adjustmentAmount > 0 ? 'success' : 'danger'"
                [value]="(revaluation.adjustmentAmount > 0 ? 'currencyRevaluation.gainAmount' : 'currencyRevaluation.lossAmount') | translate: { amount: (revaluation.adjustmentAmount | number: '1.2-2') }"
              />
            </ng-template>
          </gl-data-table>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './currency-revaluation-list.page.scss',
})
export class CurrencyRevaluationListPage {
  private readonly currencyRevaluationService = inject(CurrencyRevaluationService);
  private readonly accountService = inject(AccountService);
  private readonly currencyService = inject(CurrencyService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly runDialogOpen = signal(false);
  protected readonly revaluations = signal<CurrencyRevaluation[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly running = signal(false);

  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount && a.isActive));
  protected readonly nonBaseCurrencies = computed(() => this.currencies().filter((c) => !c.isBaseCurrency));

  protected readonly companies = signal<Company[]>([]);

  protected readonly form = this.formBuilder.nonNullable.group({
    accountId: [null as string | null, Validators.required],
    currencyCode: [null as string | null, Validators.required],
    fiscalPeriodId: [null as string | null, Validators.required],
    periodEndDate: [today(), Validators.required],
    gainAccountId: [null as string | null, Validators.required],
    lossAccountId: [null as string | null, Validators.required],
    companyId: [null as string | null],
  });

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companies.set(companies));
    this.loadRevaluations();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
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

  protected readonly columns = computed<DataTableColumn<CurrencyRevaluation>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'account', header: this.translate.instant('common.account'), alwaysVisible: true, cell: (row) => `${row.accountCode} -- ${row.accountName}` },
      { key: 'currency', header: this.translate.instant('common.currency'), cell: (row) => row.currencyCode },
      { key: 'periodEnd', header: this.translate.instant('currencyRevaluation.periodEnd'), cell: (row) => row.periodEndDate },
      { key: 'foreignBalance', header: this.translate.instant('currencyRevaluation.foreignBalance'), cell: (row) => this.decimalPipe.transform(row.foreignBalance, '1.2-2') ?? '' },
      { key: 'rateUsed', header: this.translate.instant('currencyRevaluation.rateUsed'), cell: (row) => String(row.rateUsed) },
      { key: 'adjustment', header: this.translate.instant('currencyRevaluation.adjustment'), exportable: false },
    ];
  });

  protected run(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.accountId === null || value.currencyCode === null || value.fiscalPeriodId === null || value.gainAccountId === null || value.lossAccountId === null) {
      return;
    }

    this.running.set(true);

    this.currencyRevaluationService
      .run(
        {
          accountId: value.accountId,
          currencyCode: value.currencyCode,
          fiscalPeriodId: value.fiscalPeriodId,
          periodEndDate: value.periodEndDate,
          gainAccountId: value.gainAccountId,
          lossAccountId: value.lossAccountId,
          companyId: value.companyId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.runDialogOpen.set(false);
          this.toastService.success(this.translate.instant('currencyRevaluation.posted'));
          this.running.set(false);
          this.loadRevaluations();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('currencyRevaluation.runFailed'));
          this.running.set(false);
        },
      });
  }

  private loadRevaluations(): void {
    this.currencyRevaluationService.list().subscribe((revaluations) => this.revaluations.set(revaluations));
  }
}
