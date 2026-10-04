import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  imports: [AppShellLayoutComponent, FormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'payslips.list.title' | translate }}</h1>

        <section class="master-data-page__card">
          <div class="eval-page__row">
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
          </div>

          <p-table [value]="payslips()" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'payslips.list.employee' | translate }}</th>
                <th>{{ 'common.currency' | translate }}</th>
                <th>{{ 'payslips.list.grossEarnings' | translate }}</th>
                <th>{{ 'payslips.list.deductions' | translate }}</th>
                <th>{{ 'payslips.list.netPay' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-p>
              <tr (click)="open(p)" class="master-data-page__row">
                <td>{{ p.employeeName }}</td>
                <td>{{ p.currency ?? '—' }}</td>
                <td>{{ p.grossEarnings }}</td>
                <td>{{ p.totalDeductions }}</td>
                <td>{{ p.netPay }}</td>
                <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(p.status)">{{ statusLabels()[p.status] ?? p.status }}</span></td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr><td colspan="6" class="master-data-page__empty">{{ 'payslips.list.noResults' | translate }}</td></tr>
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
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly payslips = signal<Payslip[]>([]);

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(PAYSLIP_STATUSES.map((s) => [s.name, this.translate.instant(`payslips.statuses.${s.translationKey}`)])) as Partial<Record<string, string>>;
  });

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
      error: () => this.toastService.error(this.translate.instant('payslips.toast.loadFailed')),
    });
  }

  protected open(payslip: Payslip): void {
    this.router.navigate(['/payslips', payslip.id]);
  }
}
