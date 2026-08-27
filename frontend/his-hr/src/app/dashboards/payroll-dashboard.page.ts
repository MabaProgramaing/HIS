import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PayrollDashboard } from './dashboard.models';
import { DashboardsService } from './dashboards.service';

@Component({
  selector: 'his-hr-payroll-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Payroll Dashboard</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            Payroll Run <span class="dashboard-page__field-required" aria-hidden="true">*</span>
            <select class="dashboard-page__select" [ngModel]="payrollRunId()" (ngModelChange)="onPayrollRunChange($event)">
              <option [ngValue]="null">Select payroll run...</option>
              @for (run of payrollRuns(); track run.id) {
                <option [ngValue]="run.id">{{ run.payrollRunNumber }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            Trend Run Count
            <input class="dashboard-page__select" type="number" [ngModel]="trendRunCount()" (ngModelChange)="onTrendRunCountChange($event)" />
          </label>
        </div>

        @if (!payrollRunId()) {
          <p class="dashboard-page__empty">Select a payroll run to view its dashboard.</p>
        } @else if (loading()) {
          <p class="dashboard-page__empty">Loading...</p>
        } @else if (dashboard(); as d) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Gross Payroll</span>
              <span class="dashboard-page__kpi-value">{{ d.grossPayroll | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Net Payroll</span>
              <span class="dashboard-page__kpi-value">{{ d.netPayroll | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Allowances</span>
              <span class="dashboard-page__kpi-value">{{ d.allowances | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime</span>
              <span class="dashboard-page__kpi-value">{{ d.overtime | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Employer Contributions</span>
              <span class="dashboard-page__kpi-value">{{ d.employerContributions | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Gross Variance</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="(d.grossVariancePercent ?? 0) < 0">
                {{ d.grossVariancePercent === null ? '—' : (d.grossVariancePercent | number: '1.1-1') + '%' }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Net Variance</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="(d.netVariancePercent ?? 0) < 0">
                {{ d.netVariancePercent === null ? '—' : (d.netVariancePercent | number: '1.1-1') + '%' }}
              </span>
            </div>
          </div>

          <h2 class="dashboard-page__section-title">Cost by Department</h2>
          @if (d.departmentCost.length === 0) {
            <p class="dashboard-page__empty">No data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Org Unit</th>
                    <th>Total Cost</th>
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

          <h2 class="dashboard-page__section-title">Cost by Cost Center</h2>
          @if (d.costCenterCost.length === 0) {
            <p class="dashboard-page__empty">No data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Cost Center</th>
                    <th>Total Cost</th>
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

          <h2 class="dashboard-page__section-title">Trend</h2>
          @if (d.trend.length === 0) {
            <p class="dashboard-page__empty">No trend data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Run</th>
                    <th>Pay Period</th>
                    <th>Gross Earnings</th>
                    <th>Net Pay</th>
                  </tr>
                </thead>
                <tbody>
                  @for (point of d.trend; track point.payrollRunNumber) {
                    <tr>
                      <td>{{ point.payrollRunNumber }}</td>
                      <td>{{ point.payPeriodStart }} to {{ point.payPeriodEnd }}</td>
                      <td>{{ point.grossEarnings | number: '1.0-2' }}</td>
                      <td>{{ point.netPay | number: '1.0-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">Failed to load payroll dashboard.</p>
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
        this.toastService.error('Failed to load payroll dashboard.');
        this.loading.set(false);
      },
    });
  }
}
