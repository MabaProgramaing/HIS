import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PayrollDashboard } from './dashboard.models';
import { DashboardsService } from './dashboards.service';

@Component({
  selector: 'his-hr-payroll-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'dashboards.payroll.title' | translate }}</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'dashboards.payroll.payrollRun' | translate }} <span class="dashboard-page__field-required" aria-hidden="true">*</span>
            <select class="dashboard-page__select" [ngModel]="payrollRunId()" (ngModelChange)="onPayrollRunChange($event)">
              <option [ngValue]="null">{{ 'dashboards.payroll.selectPayrollRun' | translate }}</option>
              @for (run of payrollRuns(); track run.id) {
                <option [ngValue]="run.id">{{ run.payrollRunNumber }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'dashboards.payroll.trendRunCount' | translate }}
            <input class="dashboard-page__select" type="number" [ngModel]="trendRunCount()" (ngModelChange)="onTrendRunCountChange($event)" />
          </label>
        </div>

        @if (!payrollRunId()) {
          <p class="dashboard-page__empty">{{ 'dashboards.payroll.selectRunPrompt' | translate }}</p>
        } @else if (loading()) {
          <p class="dashboard-page__empty">{{ 'dashboards.common.loading' | translate }}</p>
        } @else if (dashboard(); as d) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.grossPayroll' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.grossPayroll | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.netPayroll' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.netPayroll | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.allowances' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.allowances | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.overtime' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.overtime | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.employerContributions' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.employerContributions | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.grossVariance' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="(d.grossVariancePercent ?? 0) < 0">
                {{ d.grossVariancePercent === null ? '—' : (d.grossVariancePercent | number: '1.1-1') + '%' }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.payroll.kpis.netVariance' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="(d.netVariancePercent ?? 0) < 0">
                {{ d.netVariancePercent === null ? '—' : (d.netVariancePercent | number: '1.1-1') + '%' }}
              </span>
            </div>
          </div>

          <h2 class="dashboard-page__section-title">{{ 'dashboards.payroll.sections.costByDepartment' | translate }}</h2>
          @if (d.departmentCost.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.common.noData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'dashboards.common.orgUnit' | translate }}</th>
                    <th>{{ 'dashboards.common.totalCost' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.departmentCost; track row.orgUnitId) {
                    <tr>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.totalCost | number: '1.0-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">{{ 'dashboards.payroll.sections.costByCostCenter' | translate }}</h2>
          @if (d.costCenterCost.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.common.noData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'dashboards.common.costCenter' | translate }}</th>
                    <th>{{ 'dashboards.common.totalCost' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.costCenterCost; track row.costCenterId ?? row.costCenterName) {
                    <tr>
                      <td>{{ row.costCenterName }}</td>
                      <td>{{ row.totalCost | number: '1.0-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">{{ 'dashboards.payroll.sections.trend' | translate }}</h2>
          @if (d.trend.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.payroll.noTrendData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'dashboards.payroll.table.run' | translate }}</th>
                    <th>{{ 'dashboards.payroll.table.payPeriod' | translate }}</th>
                    <th>{{ 'dashboards.payroll.table.grossEarnings' | translate }}</th>
                    <th>{{ 'dashboards.payroll.table.netPay' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (point of d.trend; track point.payrollRunNumber) {
                    <tr>
                      <td>{{ point.payrollRunNumber }}</td>
                      <td>{{ point.payPeriodStart }} {{ 'dashboards.common.to' | translate }} {{ point.payPeriodEnd }}</td>
                      <td>{{ point.grossEarnings | number: '1.0-2' }}</td>
                      <td>{{ point.netPay | number: '1.0-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">{{ 'dashboards.payroll.toast.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class PayrollDashboardPage {
  private readonly dashboardsService = inject(DashboardsService);
  private readonly payrollRunService = inject(PayrollRunService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly payrollRuns = signal<PayrollRun[]>([]);
  protected readonly payrollRunId = signal<string | null>(null);
  protected readonly trendRunCount = signal(6);
  protected readonly dashboard = signal<PayrollDashboard | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.payrollRunService.list(null, null).subscribe((runs) => this.payrollRuns.set([...runs]));
  }

  protected onPayrollRunChange(value: string | null): void {
    this.payrollRunId.set(value);
    this.load();
  }

  protected onTrendRunCountChange(value: number): void {
    this.trendRunCount.set(value || 6);
    this.load();
  }

  private load(): void {
    const payrollRunId = this.payrollRunId();

    if (!payrollRunId) {
      this.dashboard.set(null);
      return;
    }

    this.loading.set(true);

    this.dashboardsService.getPayroll(payrollRunId, this.trendRunCount()).subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('dashboards.payroll.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
