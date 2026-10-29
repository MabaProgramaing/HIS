import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, DataTableComponent, DataTableFiltersDirective, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PAYSLIP_STATUSES, Payslip } from './payslips.models';
import { PayslipService } from './payslips.service';

@Component({
  selector: 'his-hr-payslips-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, SelectModule, DataTableComponent, DataTableFiltersDirective, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <gl-data-table
          [items]="payslips()"
          [columns]="columns()"
          [lazy]="false"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'payslips.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          (rowClick)="open($event)"
        >
          <ng-template glFilters>
            <label class="master-data-page__field" for="payslip-filter-run">
              {{ 'payslips.list.payrollRun' | translate }}
              <p-select
                inputId="payslip-filter-run"
                [(ngModel)]="filterPayrollRunId"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="load()"
                [options]="runs()"
                optionLabel="payrollRunNumber"
                optionValue="id"
                [placeholder]="'payslips.list.allPayrollRuns' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="payslip-filter-employee">
              {{ 'payslips.list.employee' | translate }}
              <p-select
                inputId="payslip-filter-employee"
                [(ngModel)]="filterEmployeeId"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="load()"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                [placeholder]="'payslips.list.allEmployees' | translate"
                [showClear]="true"
                [filter]="true"
                fluid
              />
            </label>
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PayslipsPage {
  private readonly payslipService = inject(PayslipService);
  private readonly payrollRunService = inject(PayrollRunService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly payslips = signal<Payslip[]>([]);

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(PAYSLIP_STATUSES.map((s) => [s.name, this.translate.instant(`payslips.statuses.${s.translationKey}`)])) as Partial<Record<string, string>>;
  });

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    const run = this.runs().find((r) => r.id === this.filterPayrollRunId);
    const employee = this.employees().find((e) => e.id === this.filterEmployeeId);
    if (run) summary.push(run.payrollRunNumber);
    if (employee) summary.push(employee.fullName);
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<Payslip>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('payslips.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'currency', header: this.translate.instant('common.currency'), cell: (row) => row.currency ?? '—' },
      { key: 'grossEarnings', header: this.translate.instant('payslips.list.grossEarnings'), cell: (row) => String(row.grossEarnings) },
      { key: 'deductions', header: this.translate.instant('payslips.list.deductions'), cell: (row) => String(row.totalDeductions) },
      { key: 'netPay', header: this.translate.instant('payslips.list.netPay'), cell: (row) => String(row.netPay) },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.statusLabels()[row.status] ?? row.status, tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  protected filterPayrollRunId: string | null = null;
  protected filterEmployeeId: string | null = null;

  protected clearFilters(): void {
    this.filterPayrollRunId = null;
    this.filterEmployeeId = null;
    this.load();
  }

  constructor() {
    this.payrollRunService.list(null, null).subscribe((runs) => this.runs.set([...runs]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.queryParamMap.subscribe((params) => {
      this.filterPayrollRunId = params.get('payrollRunId');
      this.load();
    });
  }

  protected load(): void {
    this.payslipService.list(this.filterPayrollRunId, this.filterEmployeeId).subscribe({
      next: (payslips) => this.payslips.set([...payslips]),
      error: () => this.toastService.error(this.translate.instant('payslips.toast.loadFailed')),
    });
  }

  protected open(payslip: Payslip): void {
    this.router.navigate(['/payslips', payslip.id]);
  }
}
