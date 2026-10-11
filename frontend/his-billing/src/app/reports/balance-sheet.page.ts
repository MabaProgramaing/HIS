import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { RouterLink } from '@angular/router';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { BalanceSheet } from './balance-sheet.models';
import { BalanceSheetService } from './balance-sheet.service';

@Component({
  selector: 'his-billing-balance-sheet-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, RouterLink, CardModule, SelectModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="bs-page">
        <header class="bs-page__header">
          <div>
            <h1>Balance Sheet</h1>
            <p class="bs-page__subtitle">Assets, Liabilities, and Equity (spec §6 Financial Statements), each cumulative since inception through the selected period -- carrying forward across fiscal-year boundaries the way a real balance sheet account does. Equity also includes a computed "Current Year Earnings" line (this year's own Revenue minus Expense, scoped to the selected fiscal year alone) so Assets = Liabilities + Equity holds even before the fiscal year is formally closed; once Year-End Closing (spec §117) posts its real Closing Journal Entry, that amount moves into Retained Earnings instead and this line reads zero.</p>
          </div>
        </header>

        <p-card>
          <div class="bs-page__row">
            <label class="bs-page__field">
              Fiscal Year
              <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" placeholder="Select fiscal year..." [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="bs-page__field">
              Fiscal Period
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="bs-page__field">
              Company
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="All companies" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="bs-page__subtitle">Loading...</p>
          </p-card>
        } @else if (balanceSheet() === null) {
          <p-card>
            <div class="bs-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-book" aria-hidden="true"></i></span>
              <p class="billing-empty__title">Select a fiscal period</p>
              <p class="billing-empty__subtitle">Pick a fiscal year and period above to view its balance sheet.</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="balanceSheet()!.fiscalYearName + ' -- through ' + balanceSheet()!.fiscalPeriodName">
            <div class="bs-page__section">
              <h2>Assets</h2>
              <table class="bs-page__table">
                <tbody>
                  @for (line of balanceSheet()!.assets; track line.accountId) {
                    <tr class="bs-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                      <td class="bs-page__code">{{ line.accountCode }}</td>
                      <td>{{ line.accountName }}</td>
                      <td class="bs-page__amount">{{ line.balance | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="bs-page__totals-row">
                    <td colspan="2">Total Assets</td>
                    <td class="bs-page__amount">{{ balanceSheet()!.totalAssets | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div class="bs-page__section">
              <h2>Liabilities</h2>
              <table class="bs-page__table">
                <tbody>
                  @for (line of balanceSheet()!.liabilities; track line.accountId) {
                    <tr class="bs-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                      <td class="bs-page__code">{{ line.accountCode }}</td>
                      <td>{{ line.accountName }}</td>
                      <td class="bs-page__amount">{{ line.balance | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="bs-page__totals-row">
                    <td colspan="2">Total Liabilities</td>
                    <td class="bs-page__amount">{{ balanceSheet()!.totalLiabilities | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div class="bs-page__section">
              <h2>Equity</h2>
              <table class="bs-page__table">
                <tbody>
                  @for (line of balanceSheet()!.equity; track line.accountId) {
                    <tr class="bs-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                      <td class="bs-page__code">{{ line.accountCode }}</td>
                      <td>{{ line.accountName }}</td>
                      <td class="bs-page__amount">{{ line.balance | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="bs-page__totals-row">
                    <td colspan="2">Total Equity</td>
                    <td class="bs-page__amount">{{ balanceSheet()!.totalEquity | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div class="bs-page__equation">
              <span>Assets ({{ balanceSheet()!.totalAssets | number: '1.2-2' }}) vs. Liabilities + Equity ({{ liabilitiesPlusEquity() | number: '1.2-2' }})</span>
              <p-tag [severity]="isBalanced() ? 'success' : 'warn'" [value]="isBalanced() ? 'Balanced' : 'Unclosed Net Income of ' + unclosedNetIncome().toFixed(2)" />
            </div>
            @if (balanceSheet()!.reportingCurrencyCode; as code) {
              <p class="bs-page__subtitle">
                Also in {{ code }}: Assets {{ balanceSheet()!.totalAssetsReportingCurrency | number: '1.2-2' }},
                Liabilities {{ balanceSheet()!.totalLiabilitiesReportingCurrency | number: '1.2-2' }},
                Equity {{ balanceSheet()!.totalEquityReportingCurrency | number: '1.2-2' }}
              </p>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './balance-sheet.page.scss',
})
export class BalanceSheetPage {
  private readonly balanceSheetService = inject(BalanceSheetService);
  private readonly fiscalYearService = inject(FiscalYearService);

  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly companyId = signal<string | null>(null);

  /** Balances are since inception (spec §6), so the account-activity drill-down runs from the earliest fiscal year's
   * own start through the selected period's own end (spec §75). */
  protected activityParams(accountId: string): Record<string, string> {
    const from = this.fiscalYears().reduce((earliest, y) => (earliest === '' || y.startDate < earliest ? y.startDate : earliest), '');
    const to = this.fiscalPeriods().find((p) => p.id === this.selectedFiscalPeriodId())?.endDate ?? '';
    const params: Record<string, string> = { accountId, from, to };

    if (this.companyId()) {
      params['companyId'] = this.companyId()!;
    }

    return params;
  }
  protected readonly companies = signal<Company[]>([]);
  protected readonly balanceSheet = signal<BalanceSheet | null>(null);
  protected readonly loading = signal(false);

  protected readonly liabilitiesPlusEquity = computed(() => {
    const bs = this.balanceSheet();
    return bs === null ? 0 : bs.totalLiabilities + bs.totalEquity;
  });

  protected readonly unclosedNetIncome = computed(() => {
    const bs = this.balanceSheet();
    return bs === null ? 0 : bs.totalAssets - (bs.totalLiabilities + bs.totalEquity);
  });

  protected readonly isBalanced = computed(() => {
    const bs = this.balanceSheet();
    return bs !== null && bs.totalAssets === bs.totalLiabilities + bs.totalEquity;
  });

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companies.set(companies));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.selectedFiscalPeriodId.set(null);
    this.balanceSheet.set(null);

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
      this.balanceSheet.set(null);
      return;
    }

    this.loading.set(true);
    this.balanceSheetService.get(fiscalPeriodId, this.companyId()).subscribe({
      next: (balanceSheet) => {
        this.balanceSheet.set(balanceSheet);
        this.loading.set(false);
      },
      error: () => {
        this.balanceSheet.set(null);
        this.loading.set(false);
      },
    });
  }
}
