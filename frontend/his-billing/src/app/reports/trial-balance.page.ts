import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { BillingExportService } from '../shared/billing-export.service';
import { Company, CompanyService } from '../shared/company.service';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TrialBalance } from './trial-balance.models';
import { TrialBalanceService } from './trial-balance.service';

@Component({
  selector: 'his-billing-trial-balance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, ButtonModule, DecimalPipe, FormsModule, RouterLink, CardModule, SelectModule, TableModule, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="tb-page">
        <header class="tb-page__header">
          <div>
            <h1>{{ 'reports.trialBalance.title' | translate }}</h1>
            <p class="tb-page__subtitle">{{ 'reports.trialBalance.subtitle' | translate }}</p>
          </div>
          @if (exporter.canExport()) {
            <p-button [label]="'common.exportCsv' | translate" icon="pi pi-download" severity="secondary" [loading]="exporter.exporting()" [disabled]="selectedFiscalPeriodId() === null" (onClick)="exportCsv()" />
          }
        </header>

        <p-card>
          <div class="tb-page__row">
            <label class="tb-page__field">
              {{ 'reports.shared.fiscalYear' | translate }}
              <p-select [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onFiscalYearChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="tb-page__field">
              {{ 'reports.shared.fiscalPeriod' | translate }}
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'reports.shared.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
            <label class="tb-page__field">
              {{ 'reports.shared.company' | translate }}
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'reports.shared.allCompanies' | translate" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="tb-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (trialBalance() === null) {
          <p-card>
            <div class="tb-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-chart-bar" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'reports.shared.selectFiscalPeriod' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'reports.trialBalance.emptySubtitle' | translate }}</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="'reports.shared.through' | translate: { year: trialBalance()!.fiscalYearName, period: trialBalance()!.fiscalPeriodName }">
            @if (trialBalance()!.lines.length === 0) {
              <p class="tb-page__subtitle">{{ 'reports.trialBalance.noActivity' | translate }}</p>
            } @else {
              <p-table [value]="trialBalance()!.lines" dataKey="accountId" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.account' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'common.debit' | translate }}</th>
                    <th>{{ 'common.credit' | translate }}</th>
                    <th>{{ 'common.balance' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr class="tb-page__account-row" routerLink="/account-activity" [queryParams]="activityParams(line.accountId)">
                    <td class="tb-page__code">{{ line.accountCode }}</td>
                    <td>{{ line.accountName }}</td>
                    <td>{{ ('reports.accountType.' + line.accountType) | translate }}</td>
                    <td>{{ line.totalDebit | number: '1.2-2' }}</td>
                    <td>{{ line.totalCredit | number: '1.2-2' }}</td>
                    <td>{{ line.balance | number: '1.2-2' }} <span class="tb-page__normal-balance">{{ ('reports.normalBalance.' + line.normalBalance) | translate }}</span></td>
                  </tr>
                </ng-template>
                <ng-template #footer>
                  <tr class="tb-page__totals-row">
                    <td colspan="3">{{ 'common.total' | translate }}</td>
                    <td>{{ trialBalance()!.totalDebit | number: '1.2-2' }}</td>
                    <td>{{ trialBalance()!.totalCredit | number: '1.2-2' }}</td>
                    <td>
                      <p-tag [severity]="isBalanced() ? 'success' : 'danger'" [value]="(isBalanced() ? 'reports.shared.balanced' : 'reports.trialBalance.outOfBalance') | translate" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
              @if (trialBalance()!.reportingCurrencyCode; as code) {
                <p class="tb-page__subtitle">
                  {{ 'reports.trialBalance.alsoIn' | translate: { code: code, debit: (trialBalance()!.totalDebitReportingCurrency | number: '1.2-2'), credit: (trialBalance()!.totalCreditReportingCurrency | number: '1.2-2') } }}
                </p>
              }
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './trial-balance.page.scss',
})
export class TrialBalancePage {
  private readonly trialBalanceService = inject(TrialBalanceService);
  private readonly fiscalYearService = inject(FiscalYearService);

  protected readonly exporter = inject(BillingExportService);

  protected exportCsv(): void {
    this.exporter.download('/billing/reports/trial-balance', { fiscalPeriodId: this.selectedFiscalPeriodId() ?? undefined, companyId: this.companyId() ?? undefined }, 'trial-balance');
  }

  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly companyId = signal<string | null>(null);
  protected readonly companies = signal<Company[]>([]);
  protected readonly trialBalance = signal<TrialBalance | null>(null);
  protected readonly loading = signal(false);

  /** Since-inception "from" for the account-activity drill-down (spec §75) -- this report's own scope --
   * through the selected period's own end date. */
  protected activityParams(accountId: string): Record<string, string> {
    const to = this.fiscalPeriods().find((p) => p.id === this.selectedFiscalPeriodId())?.endDate ?? '';
    const params: Record<string, string> = { accountId, from: '1900-01-01', to };

    if (this.companyId()) {
      params['companyId'] = this.companyId()!;
    }

    return params;
  }

  protected readonly isBalanced = computed(() => {
    const tb = this.trialBalance();
    return tb !== null && tb.totalDebit === tb.totalCredit;
  });

  constructor() {
    inject(CompanyService).list().subscribe((companies) => this.companies.set(companies));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.selectedFiscalPeriodId.set(null);
    this.trialBalance.set(null);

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
      this.trialBalance.set(null);
      return;
    }

    this.loading.set(true);
    this.trialBalanceService.get(fiscalPeriodId, this.companyId()).subscribe({
      next: (trialBalance) => {
        this.trialBalance.set(trialBalance);
        this.loading.set(false);
      },
      error: () => {
        this.trialBalance.set(null);
        this.loading.set(false);
      },
    });
  }
}
