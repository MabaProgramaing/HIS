import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { Payslip } from './payslips.models';
import { PayslipService } from './payslips.service';

@Component({
  selector: 'his-hr-payslips-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Payslips</h1>

        <section class="master-data-page__card">
          <div class="eval-page__row">
            <label class="master-data-page__field" for="payslip-filter-run">
              Payroll Run
              <p-select
                inputId="payslip-filter-run"
                [(ngModel)]="filterPayrollRunId"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="load()"
                [options]="runs()"
                optionLabel="payrollRunNumber"
                optionValue="id"
                placeholder="All payroll runs"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="payslip-filter-employee">
              Employee
              <p-select
                inputId="payslip-filter-employee"
                [(ngModel)]="filterEmployeeId"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="load()"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                placeholder="All employees"
                [showClear]="true"
                [filter]="true"
                fluid
              />
            </label>
          </div>

          <p-table [value]="payslips()" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Employee</th>
                <th>Gross Earnings</th>
                <th>Deductions</th>
                <th>Net Pay</th>
                <th>Status</th>
              </tr>
            </ng-template>
            <ng-template #body let-p>
              <tr (click)="open(p)" class="master-data-page__row">
                <td>{{ p.employeeName }}</td>
                <td>{{ p.grossEarnings }}</td>
                <td>{{ p.totalDeductions }}</td>
                <td>{{ p.netPay }}</td>
                <td>{{ p.status }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr><td colspan="5" class="master-data-page__empty">No payslips found.</td></tr>
            </ng-template>
          </p-table>
        </section>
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

  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly payslips = signal<Payslip[]>([]);

  protected filterPayrollRunId: string | null = null;
  protected filterEmployeeId: string | null = null;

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
      error: () => this.toastService.error('Failed to load payslips.'),
    });
  }

  protected open(payslip: Payslip): void {
    this.router.navigate(['/payslips', payslip.id]);
  }
}
