import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { IncomeStatement } from './income-statement.models';
import { IncomeStatementService } from './income-statement.service';

@Component({
  selector: 'his-billing-income-statement-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, RouterLink, CardModule, SelectModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="is-page">
        <header class="is-page__header">
          <div>
            <h1>{{ 'reports.incomeStatement.title' | translate }}</h1>
            <p class="is-page__subtitle">{{ 'reports.incomeStatement.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card>
          <div class="is-page__row">
            <label class="is-page__field">
              {{ 'reports.shared.fiscalYear' | translate }}
              <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="is-page__field">
              {{ 'reports.shared.fiscalPeriod' | translate }}
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="is-page__field">
              {{ 'reports.shared.company' | translate }}
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'reports.shared.allCompanies' | translate" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="is-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (incomeStatement() === null) {
          <p-card>
            <div class="is-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'reports.shared.selectFiscalPeriod' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'reports.incomeStatement.emptySubtitle' | translate }}</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="'reports.shared.through' | translate: { year: incomeStatement()!.fiscalYearName, period: incomeStatement()!.fiscalPeriodName }">
            <div class="is-page__section">
              <h2>{{ 'reports.incomeStatement.revenue' | translate }}</h2>
              <table class="is-page__table">
                <tbody>
                  @for (line of incomeStatement()!.revenue; track line.accountId) {
                    <tr class="is-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                      <td class="is-page__code">{{ line.accountCode }}</td>
                      <td>{{ line.accountName }}</td>
                      <td class="is-page__amount">{{ line.amount | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="is-page__totals-row">
                    <td colspan="2">{{ 'reports.incomeStatement.totalRevenue' | translate }}</td>
                    <td class="is-page__amount">{{ incomeStatement()!.totalRevenue | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div class="is-page__section">
              <h2>{{ 'reports.incomeStatement.expenses' | translate }}</h2>
              <table class="is-page__table">
                <tbody>
                  @for (line of incomeStatement()!.expenses; track line.accountId) {
                    <tr class="is-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                      <td class="is-page__code">{{ line.accountCode }}</td>
                      <td>{{ line.accountName }}</td>
                      <td class="is-page__amount">{{ line.amount | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="is-page__totals-row">
                    <td colspan="2">{{ 'reports.incomeStatement.totalExpenses' | translate }}</td>
                    <td class="is-page__amount">{{ incomeStatement()!.totalExpenses | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div class="is-page__net-income" [class.is-page__net-income--negative]="(incomeStatement()!.netIncome ?? 0) < 0">
              <span>{{ 'reports.incomeStatement.netIncome' | translate }}</span>
              @if (incomeStatement()!.netIncome === null) {
                <span class="is-page__amount"><i class="pi pi-lock" aria-hidden="true"></i> {{ 'reports.shared.restricted' | translate }}</span>
              } @else {
                <span class="is-page__amount">{{ incomeStatement()!.netIncome | number: '1.2-2' }}</span>
              }
            </div>
            @if (incomeStatement()!.reportingCurrencyCode; as code) {
              <p class="is-page__subtitle">
                {{ 'reports.incomeStatement.alsoIn' | translate: { code: code, revenue: (incomeStatement()!.totalRevenueReportingCurrency | number: '1.2-2'), expenses: (incomeStatement()!.totalExpensesReportingCurrency | number: '1.2-2') } }}
                @if (incomeStatement()!.netIncomeReportingCurrency !== null) {
                  {{ 'reports.incomeStatement.alsoInNetIncome' | translate: { amount: (incomeStatement()!.netIncomeReportingCurrency | number: '1.2-2') } }}
                }
              </p>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './income-statement.page.scss',
})
export class IncomeStatementPage {
  private readonly incomeStatementService = inject(IncomeStatementService);
  private readonly fiscalYearService = inject(FiscalYearService);

  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly companyId = signal<string | null>(null);
  protected readonly companies = signal<Company[]>([]);
  protected readonly incomeStatement = signal<IncomeStatement | null>(null);
  protected readonly loading = signal(false);

  /** The fiscal year's own start through the selected period's own end for the account-activity drill-down
   * (spec §75) -- Revenue/Expense accounts reset each fiscal year, unlike Balance Sheet's since-inception scope. */
  protected activityParams(accountId: string): Record<string, string> {
    const from = this.fiscalYears().find((y) => y.id === this.selectedFiscalYearId())?.startDate ?? '';
    const to = this.fiscalPeriods().find((p) => p.id === this.selectedFiscalPeriodId())?.endDate ?? '';
    const params: Record<string, string> = { accountId, from, to };

    if (this.companyId()) {
      params['companyId'] = this.companyId()!;
    }

    return params;
  }

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companies.set(companies));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.selectedFiscalPeriodId.set(null);
    this.incomeStatement.set(null);

    if (fiscalYearId) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected onCompanyChange(companyId: string | null): void {
    this.companyId.set(companyId);
    this.onFiscalPeriodChange(this.selectedFiscalPeriodId());
  }

  protected onFiscalPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedFiscalPeriodId.set(fiscalPeriodId);

    if (fiscalPeriodId === null) {
      this.incomeStatement.set(null);
      return;
    }

    this.loading.set(true);
    this.incomeStatementService.get(fiscalPeriodId, this.companyId()).subscribe({
      next: (incomeStatement) => {
        this.incomeStatement.set(incomeStatement);
        this.loading.set(false);
      },
      error: () => {
        this.incomeStatement.set(null);
        this.loading.set(false);
      },
    });
  }
}
