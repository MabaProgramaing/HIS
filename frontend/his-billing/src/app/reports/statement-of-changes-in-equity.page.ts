import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { StatementOfChangesInEquity } from './statement-of-changes-in-equity.models';
import { StatementOfChangesInEquityService } from './statement-of-changes-in-equity.service';

@Component({
  selector: 'his-billing-statement-of-changes-in-equity-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, CardModule, SelectModule, TagModule, TranslatePipe, RouterLink],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="soe-page">
        <header class="soe-page__header">
          <div>
            <h1>{{ 'reports.changesInEquity.title' | translate }}</h1>
            <p class="soe-page__subtitle">{{ 'reports.changesInEquity.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card>
          <div class="soe-page__row">
            <label class="soe-page__field">
              {{ 'reports.shared.fiscalYear' | translate }}
              <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="soe-page__field">
              {{ 'reports.shared.fiscalPeriod' | translate }}
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="soe-page__field">
              {{ 'reports.shared.company' | translate }}
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'reports.shared.allCompanies' | translate" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="soe-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (statement() === null) {
          <p-card>
            <div class="soe-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-chart-line" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'reports.shared.selectFiscalPeriod' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'reports.changesInEquity.emptySubtitle' | translate }}</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="'reports.shared.through' | translate: { year: statement()!.fiscalYearName, period: statement()!.fiscalPeriodName }">
            <table class="soe-page__table">
              <thead>
                <tr>
                  <th>{{ 'common.account' | translate }}</th>
                  <th class="soe-page__amount">{{ 'reports.changesInEquity.beginning' | translate }}</th>
                  <th class="soe-page__amount">{{ 'reports.changesInEquity.activity' | translate }}</th>
                  <th class="soe-page__amount">{{ 'reports.changesInEquity.ending' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (account of statement()!.equityAccounts; track account.accountId) {
                  <tr class="soe-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(account.accountId)">
                    <td>{{ account.accountCode }} -- {{ account.accountName }}</td>
                    <td class="soe-page__amount">{{ account.beginningBalance | number: '1.2-2' }}</td>
                    <td class="soe-page__amount">{{ account.periodActivity | number: '1.2-2' }}</td>
                    <td class="soe-page__amount">{{ account.endingBalance | number: '1.2-2' }}</td>
                  </tr>
                }
                <tr class="soe-page__totals-row">
                  <td>{{ 'reports.shared.totalEquity' | translate }}</td>
                  <td class="soe-page__amount">{{ statement()!.totalBeginningEquity | number: '1.2-2' }}</td>
                  <td class="soe-page__amount">{{ statement()!.totalPeriodActivity | number: '1.2-2' }}</td>
                  <td class="soe-page__amount">{{ statement()!.totalEndingEquity | number: '1.2-2' }}</td>
                </tr>
              </tbody>
            </table>

            <div class="soe-page__closing">
              <div class="soe-page__closing-row">
                <span>{{ 'reports.changesInEquity.netIncomeUnclosed' | translate }}</span>
                <span class="soe-page__amount">{{ statement()!.netIncomeForPeriod | number: '1.2-2' }}</span>
              </div>
              <div class="soe-page__closing-row soe-page__closing-row--total">
                <span>{{ 'reports.changesInEquity.impliedEnding' | translate }}</span>
                <span class="soe-page__amount">{{ statement()!.impliedEndingEquityIfClosed | number: '1.2-2' }}</span>
              </div>
              <p class="soe-page__subtitle">{{ 'reports.changesInEquity.note' | translate }}</p>
              @if (statement()!.reportingCurrencyCode; as code) {
                <p class="soe-page__subtitle">
                  {{ 'reports.changesInEquity.alsoIn' | translate: { code: code, totalEquity: (statement()!.totalEndingEquityReportingCurrency | number: '1.2-2'), implied: (statement()!.impliedEndingEquityIfClosedReportingCurrency | number: '1.2-2') } }}
                </p>
              }
            </div>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './statement-of-changes-in-equity.page.scss',
})
export class StatementOfChangesInEquityPage {
  private readonly statementService = inject(StatementOfChangesInEquityService);
  private readonly fiscalYearService = inject(FiscalYearService);

  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly companyId = signal<string | null>(null);

  /** Equity balances are since inception, so the account-activity drill-down runs from the earliest fiscal year's own
   * start through the selected period's own end (spec §75) -- the same scope the balance sheet uses. */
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
  protected readonly statement = signal<StatementOfChangesInEquity | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companies.set(companies));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.selectedFiscalPeriodId.set(null);
    this.statement.set(null);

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
      this.statement.set(null);
      return;
    }

    this.loading.set(true);
    this.statementService.get(fiscalPeriodId, this.companyId()).subscribe({
      next: (statement) => {
        this.statement.set(statement);
        this.loading.set(false);
      },
      error: () => {
        this.statement.set(null);
        this.loading.set(false);
      },
    });
  }
}
