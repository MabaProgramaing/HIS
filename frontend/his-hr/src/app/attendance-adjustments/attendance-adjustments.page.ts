import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ADJUSTMENT_TYPES, AttendanceAdjustmentRequest } from './attendance-adjustment.models';
import { AttendanceAdjustmentService } from './attendance-adjustment.service';

@Component({
  selector: 'his-hr-attendance-adjustments-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Attendance Adjustments</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Adjustment Request</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="adjustment-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="adjustment-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Attendance Date" type="date" placeholder="YYYY-MM-DD" formControlName="attendanceDate" [required]="true" />
              <label class="master-data-page__field" for="adjustment-type">
                Adjustment Type <span aria-hidden="true">*</span>
                <p-select
                  inputId="adjustment-type"
                  formControlName="adjustmentType"
                  [options]="adjustmentTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input label="Requested Check-In (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ (optional)" formControlName="requestedCheckInAt" />
              <gl-input label="Requested Check-Out (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ (optional)" formControlName="requestedCheckOutAt" />
              <gl-input label="Reason" formControlName="reason" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Request</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Requests</h2>

            <p-table [value]="requests()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Date</th>
                  <th>Type</th>
                  <th>Status</th>
                  <th>Stage</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr (click)="open(r)" class="master-data-page__row">
                  <td>{{ r.employeeName }}</td>
                  <td>{{ r.attendanceDate }}</td>
                  <td>{{ r.adjustmentType }}</td>
                  <td>{{ r.status }}</td>
                  <td>{{ r.currentStage ?? '—' }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">No adjustment requests yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class AttendanceAdjustmentsPage {
  private readonly adjustmentService = inject(AttendanceAdjustmentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly adjustmentTypes = [...ADJUSTMENT_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly requests = signal<AttendanceAdjustmentRequest[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    attendanceDate: ['', Validators.required],
    adjustmentType: [1, Validators.required],
    requestedCheckInAt: [null as string | null],
    requestedCheckOutAt: [null as string | null],
    reason: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRequests();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    if (!value.requestedCheckInAt && !value.requestedCheckOutAt) {
      this.toastService.error('Enter a requested check-in and/or check-out time.');
      return;
    }

    this.creating.set(true);

    this.adjustmentService
      .create(
        {
          employeeId: value.employeeId,
          attendanceDate: value.attendanceDate,
          adjustmentType: value.adjustmentType,
          requestedCheckInAt: value.requestedCheckInAt,
          requestedCheckOutAt: value.requestedCheckOutAt,
          reason: value.reason,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Adjustment request created.');
          this.creating.set(false);
          this.router.navigate(['/attendance-adjustments', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to create adjustment request.');
          this.creating.set(false);
        },
      });
  }

  protected open(request: AttendanceAdjustmentRequest): void {
    this.router.navigate(['/attendance-adjustments', request.id]);
  }

  private loadRequests(): void {
    this.adjustmentService.list(null, null, 1, 50).subscribe((page) => this.requests.set([...page.items]));
  }
}
