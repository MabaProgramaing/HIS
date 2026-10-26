import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService, localDateKey, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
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
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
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
            <form (ngSubmit)="run()" class="reval-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="reval-page__form-actions">
                <p-button type="submit" [loading]="running()" [disabled]="!formState.valid()" [label]="'currencyRevaluation.runRevaluation' | translate" />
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

  protected readonly postingAccountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly currencyOptions = computed<readonly FieldOption[]>(() => this.nonBaseCurrencies().map((c) => ({ id: c.code, label: c.code })));
  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));
  protected readonly companyOptions = computed<readonly FieldOption[]>(() => this.companies().map((c) => ({ id: c.id, label: c.code })));

  private static readonly BASE_FIELDS: readonly FieldDefinition[] = [
    { key: 'accountId', fieldType: 'select', required: true },
    { key: 'currencyCode', fieldType: 'select', required: true },
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'periodEndDate', fieldType: 'date', required: true },
    { key: 'gainAccountId', fieldType: 'select', required: true },
    { key: 'lossAccountId', fieldType: 'select', required: true },
  ];
  private static readonly COMPANY_FIELD: FieldDefinition = { key: 'companyId', fieldType: 'select' };

  protected readonly form = buildFormGroup(
    { id: 'currency-revaluation', fields: [...CurrencyRevaluationListPage.BASE_FIELDS, CurrencyRevaluationListPage.COMPANY_FIELD] },
    { periodEndDate: today() },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [
      { ...CurrencyRevaluationListPage.BASE_FIELDS[0], label: this.translate.instant('common.account'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('currencyRevaluation.selectAccount') } },
      { ...CurrencyRevaluationListPage.BASE_FIELDS[1], label: this.translate.instant('common.currency'), props: { options: this.currencyOptions(), placeholder: this.translate.instant('currencyRevaluation.selectCurrency') } },
      { ...CurrencyRevaluationListPage.BASE_FIELDS[2], label: this.translate.instant('currencyRevaluation.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('currencyRevaluation.selectPeriod') } },
      { ...CurrencyRevaluationListPage.BASE_FIELDS[3], label: this.translate.instant('currencyRevaluation.periodEndDate') },
      { ...CurrencyRevaluationListPage.BASE_FIELDS[4], label: this.translate.instant('currencyRevaluation.gainAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('currencyRevaluation.selectAccount') } },
      { ...CurrencyRevaluationListPage.BASE_FIELDS[5], label: this.translate.instant('currencyRevaluation.lossAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('currencyRevaluation.selectAccount') } },
    ];

    if (this.companies().length > 0) {
      fields.push({
        ...CurrencyRevaluationListPage.COMPANY_FIELD,
        label: this.translate.instant('currencyRevaluation.company'),
        props: { options: this.companyOptions(), showClear: true, placeholder: this.translate.instant('currencyRevaluation.wholeAccount') },
      });
    }

    return { id: 'currency-revaluation', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
