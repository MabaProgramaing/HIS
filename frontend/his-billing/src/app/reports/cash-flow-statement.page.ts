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
import { CashFlowStatement } from './cash-flow-statement.models';
import { CashFlowStatementService } from './cash-flow-statement.service';

@Component({
  selector: 'his-billing-cash-flow-statement-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, DecimalPipe, FormsModule, CardModule, SelectModule, TagModule, TranslatePipe, RouterLink],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cf-page">
        <header class="cf-page__header">
          <div>
            <h1>{{ 'reports.cashFlowStatement.title' | translate }}</h1>
            <p class="cf-page__subtitle">{{ 'reports.cashFlowStatement.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card>
          <div class="cf-page__row">
            <label class="cf-page__field">
              {{ 'reports.shared.fiscalYear' | translate }}
              <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="cf-page__field">
              {{ 'reports.shared.fiscalPeriod' | translate }}
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="cf-page__field">
              {{ 'reports.shared.company' | translate }}
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'reports.shared.allCompanies' | translate" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="cf-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (cashFlowStatement() === null) {
          <p-card>
            <div class="cf-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'reports.shared.selectFiscalPeriod' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'reports.cashFlowStatement.emptySubtitle' | translate }}</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="'reports.shared.through' | translate: { year: cashFlowStatement()!.fiscalYearName, period: cashFlowStatement()!.fiscalPeriodName }">
            <div class="cf-page__section">
              <h2>{{ 'reports.cashFlowStatement.operating' | translate }}</h2>
              @if (cashFlowStatement()!.operatingActivities.length === 0) {
                <p class="cf-page__none">{{ 'reports.cashFlowStatement.noOperating' | translate }}</p>
              } @else {
                <table class="cf-page__table">
                  <tbody>
                    @for (line of cashFlowStatement()!.operatingActivities; track line.accountId) {
                      <tr class="cf-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                        <td class="cf-page__code">{{ line.accountCode }}</td>
                        <td>{{ line.accountName }}</td>
                        <td class="cf-page__amount">{{ line.amount | number: '1.2-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              }
              <div class="cf-page__net-row"><span>{{ 'reports.cashFlowStatement.netOperating' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.netOperatingCashFlow | number: '1.2-2' }}</span></div>
            </div>

            <div class="cf-page__section">
              <h2>{{ 'reports.cashFlowStatement.investing' | translate }}</h2>
              @if (cashFlowStatement()!.investingActivities.length === 0) {
                <p class="cf-page__none">{{ 'reports.cashFlowStatement.noInvesting' | translate }}</p>
              } @else {
                <table class="cf-page__table">
                  <tbody>
                    @for (line of cashFlowStatement()!.investingActivities; track line.accountId) {
                      <tr class="cf-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                        <td class="cf-page__code">{{ line.accountCode }}</td>
                        <td>{{ line.accountName }}</td>
                        <td class="cf-page__amount">{{ line.amount | number: '1.2-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              }
              <div class="cf-page__net-row"><span>{{ 'reports.cashFlowStatement.netInvesting' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.netInvestingCashFlow | number: '1.2-2' }}</span></div>
            </div>

            <div class="cf-page__section">
              <h2>{{ 'reports.cashFlowStatement.financing' | translate }}</h2>
              @if (cashFlowStatement()!.financingActivities.length === 0) {
                <p class="cf-page__none">{{ 'reports.cashFlowStatement.noFinancing' | translate }}</p>
              } @else {
                <table class="cf-page__table">
                  <tbody>
                    @for (line of cashFlowStatement()!.financingActivities; track line.accountId) {
                      <tr class="cf-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                        <td class="cf-page__code">{{ line.accountCode }}</td>
                        <td>{{ line.accountName }}</td>
                        <td class="cf-page__amount">{{ line.amount | number: '1.2-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              }
              <div class="cf-page__net-row"><span>{{ 'reports.cashFlowStatement.netFinancing' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.netFinancingCashFlow | number: '1.2-2' }}</span></div>
            </div>

            @if (cashFlowStatement()!.uncategorizedActivities.length > 0) {
              <div class="cf-page__section">
                <h2>{{ 'reports.cashFlowStatement.uncategorized' | translate }}</h2>
                <p class="cf-page__none">{{ 'reports.cashFlowStatement.uncategorizedHint' | translate }}</p>
                <table class="cf-page__table">
                  <tbody>
                    @for (line of cashFlowStatement()!.uncategorizedActivities; track line.accountId) {
                      <tr class="cf-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                        <td class="cf-page__code">{{ line.accountCode }}</td>
                        <td>{{ line.accountName }}</td>
                        <td class="cf-page__amount">{{ line.amount | number: '1.2-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
                <div class="cf-page__net-row"><span>{{ 'reports.cashFlowStatement.netUncategorized' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.netUncategorizedCashFlow | number: '1.2-2' }}</span></div>
              </div>
            }

            <div class="cf-page__reconciliation">
              <div class="cf-page__reconciliation-row"><span>{{ 'reports.cashFlowStatement.netChange' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.netChangeInCash | number: '1.2-2' }}</span></div>
              <div class="cf-page__reconciliation-row"><span>{{ 'reports.cashFlowStatement.beginningCash' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.beginningCash | number: '1.2-2' }}</span></div>
              <div class="cf-page__reconciliation-row cf-page__reconciliation-row--total"><span>{{ 'reports.cashFlowStatement.endingCash' | translate }}</span><span class="cf-page__amount">{{ cashFlowStatement()!.endingCash | number: '1.2-2' }}</span></div>
            </div>
            @if (cashFlowStatement()!.reportingCurrencyCode; as code) {
              <p class="cf-page__subtitle">
                {{ 'reports.cashFlowStatement.alsoIn' | translate: { code: code, netChange: (cashFlowStatement()!.netChangeInCashReportingCurrency | number: '1.2-2'), beginning: (cashFlowStatement()!.beginningCashReportingCurrency | number: '1.2-2'), ending: (cashFlowStatement()!.endingCashReportingCurrency | number: '1.2-2') } }}
              </p>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cash-flow-statement.page.scss',
})
export class CashFlowStatementPage {
  private readonly cashFlowStatementService = inject(CashFlowStatementService);
  private readonly fiscalYearService = inject(FiscalYearService);

  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly companyId = signal<string | null>(null);

  /** Cash movements are the period's own activity, so the account-activity drill-down runs from the selected fiscal
   * year's start through the selected period's end (spec §75), the same scope the income statement uses. */
  protected activityParams(accountId: string): Record<string, string> {
    const from = this.fiscalYears().find((y) => y.id === this.selectedFiscalYearId())?.startDate ?? '';
    const to = this.fiscalPeriods().find((p) => p.id === this.selectedFiscalPeriodId())?.endDate ?? '';
    const params: Record<string, string> = { accountId, from, to };

    if (this.companyId()) {
      params['companyId'] = this.companyId()!;
    }

    return params;
  }
  protected readonly companies = signal<Company[]>([]);
  protected readonly cashFlowStatement = signal<CashFlowStatement | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companies.set(companies));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.selectedFiscalPeriodId.set(null);
    this.cashFlowStatement.set(null);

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
      this.cashFlowStatement.set(null);
      return;
    }

    this.loading.set(true);
    this.cashFlowStatementService.get(fiscalPeriodId, this.companyId()).subscribe({
      next: (cashFlowStatement) => {
        this.cashFlowStatement.set(cashFlowStatement);
        this.loading.set(false);
      },
      error: () => {
        this.cashFlowStatement.set(null);
        this.loading.set(false);
      },
    });
  }
}
