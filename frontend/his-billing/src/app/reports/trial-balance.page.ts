import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { BillingExportService } from '../shared/billing-export.service';
import { Company, CompanyService } from '../shared/company.service';
import { AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, type DataTableColumn } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { SelectModule } from 'primeng/select';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TrialBalance, TrialBalanceLine } from './trial-balance.models';
import { TrialBalanceService } from './trial-balance.service';

@Component({
  selector: 'his-billing-trial-balance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, ButtonModule, DataTableCellDirective, DataTableComponent, DecimalPipe, FormsModule, CardModule, SelectModule, TranslatePipe],
  providers: [DecimalPipe],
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
              <gl-data-table
                [items]="trialBalance()!.lines"
                [columns]="columns()"
                [lazy]="false"
                [rowKey]="'accountId'"
                [clickableRows]="true"
                [totals]="totals(trialBalance()!)"
                (rowClick)="goToActivity($event)"
              >
                <ng-template glCell="accountType" let-line>{{ ('reports.accountType.' + line.accountType) | translate }}</ng-template>
                <ng-template glCell="totalDebit" let-line>{{ line.totalDebit | number: '1.2-2' }}</ng-template>
                <ng-template glCell="totalCredit" let-line>{{ line.totalCredit | number: '1.2-2' }}</ng-template>
                <ng-template glCell="balance" let-line>
                  {{ line.balance | number: '1.2-2' }} <span class="tb-page__normal-balance">{{ ('reports.normalBalance.' + line.normalBalance) | translate }}</span>
                </ng-template>
              </gl-data-table>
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
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);
  private readonly router = inject(Router);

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

  protected readonly columns = computed<DataTableColumn<TrialBalanceLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'accountCode', header: this.translate.instant('common.code') },
      { key: 'accountName', header: this.translate.instant('common.account') },
      { key: 'accountType', header: this.translate.instant('common.type') },
      { key: 'totalDebit', header: this.translate.instant('common.debit') },
      { key: 'totalCredit', header: this.translate.instant('common.credit') },
      { key: 'balance', header: this.translate.instant('common.balance') },
    ];
  });

  protected totals(tb: TrialBalance): Record<string, string> {
    return {
      totalDebit: this.decimalPipe.transform(tb.totalDebit, '1.2-2') ?? '',
      totalCredit: this.decimalPipe.transform(tb.totalCredit, '1.2-2') ?? '',
      balance: this.translate.instant(tb.totalDebit === tb.totalCredit ? 'reports.shared.balanced' : 'reports.trialBalance.outOfBalance'),
    };
  }

  /** Since-inception "from" for the account-activity drill-down (spec §75) -- this report's own scope --
   * through the selected period's own end date. */
  protected goToActivity(line: TrialBalanceLine): void {
    const to = this.fiscalPeriods().find((p) => p.id === this.selectedFiscalPeriodId())?.endDate ?? '';
    const params: Record<string, string> = { accountId: line.accountId, from: '1900-01-01', to };

    if (this.companyId()) {
      params['companyId'] = this.companyId()!;
    }

    this.router.navigate(['/account-activity'], { queryParams: params });
  }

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
