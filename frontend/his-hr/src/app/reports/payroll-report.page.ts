import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PAYROLL_REPORT_TYPES, ReportResultDto } from './report.models';
import { ReportsService } from './reports.service';
import { ReportViewerComponent } from './report-viewer.component';

const PAGE_SIZE = 50;

@Component({
  selector: 'his-hr-payroll-report-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, ReportViewerComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Payroll Reports</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            Report Type
            <select class="dashboard-page__select" [ngModel]="reportType()" (ngModelChange)="onReportTypeChange($event)">
              @for (t of reportTypes; track t.value) {
                <option [ngValue]="t.value">{{ t.label }}</option>
              }
            </select>
          </label>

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
            Cost Center
            <select class="dashboard-page__select" [ngModel]="costCenterId()" (ngModelChange)="onCostCenterChange($event)">
              <option [ngValue]="null">All cost centers</option>
              @for (cc of costCenters(); track cc.id) {
                <option [ngValue]="cc.id">{{ cc.name }}</option>
              }
            </select>
          </label>
        </div>

        @if (payrollRunId()) {
          <his-hr-report-viewer
            [columns]="result()?.columns ?? []"
            [rows]="result()?.rows ?? []"
            [totalCount]="result()?.totalCount ?? 0"
            [pageNumber]="pageNumber()"
            [pageSize]="PAGE_SIZE"
            [loading]="loading()"
            (pageChange)="onPageChange($event)"
            (exportCsv)="exportCsv()"
          />
        } @else {
          <p class="dashboard-page__empty">Select a payroll run to view its report.</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class PayrollReportPage {
  private readonly reportsService = inject(ReportsService);
  private readonly payrollRunService = inject(PayrollRunService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);

  protected readonly PAGE_SIZE = PAGE_SIZE;
  protected readonly reportTypes = PAYROLL_REPORT_TYPES;

  protected readonly payrollRuns = signal<PayrollRun[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly reportType = signal<number>(1);
  protected readonly payrollRunId = signal<string | null>(null);
  protected readonly costCenterId = signal<string | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly result = signal<ReportResultDto | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.payrollRunService.list(null, null).subscribe((runs) => this.payrollRuns.set([...runs]));
    this.costCenterService.list(null, null, false, 1, 200).subscribe((page) => this.costCenters.set([...page.items]));
  }

  protected onReportTypeChange(value: number): void {
    this.reportType.set(value);
    this.pageNumber.set(1);
    this.loadIfReady();
  }

  protected onPayrollRunChange(value: string | null): void {
    this.payrollRunId.set(value);
    this.pageNumber.set(1);
    this.loadIfReady();
  }

  protected onCostCenterChange(value: string | null): void {
    this.costCenterId.set(value);
    this.pageNumber.set(1);
    this.loadIfReady();
  }

  protected onPageChange(pageNumber: number): void {
    this.pageNumber.set(pageNumber);
    this.loadIfReady();
  }

  private buildParams(payrollRunId: string) {
    return {
      reportType: this.reportType(),
      payrollRunId,
      costCenterId: this.costCenterId(),
      pageNumber: this.pageNumber(),
      pageSize: PAGE_SIZE,
    };
  }

  protected exportCsv(): void {
    const payrollRunId = this.payrollRunId();

    if (!payrollRunId) {
      return;
    }

    this.reportsService.downloadCsv('/hr/reports/payroll', this.buildParams(payrollRunId), 'payroll-report');
  }

  private loadIfReady(): void {
    const payrollRunId = this.payrollRunId();

    if (!payrollRunId) {
      this.result.set(null);
      return;
    }

    this.loading.set(true);

    this.reportsService.getPayrollReport(this.buildParams(payrollRunId)).subscribe({
      next: (result) => {
        this.result.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load payroll report.');
        this.loading.set(false);
      },
    });
  }
}
