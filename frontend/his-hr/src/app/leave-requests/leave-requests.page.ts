import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { LeaveType } from '../leave-config/leave-config.models';
import { LeaveTypeService } from '../leave-config/leave-config.service';
import { LeaveRequest } from './leave-requests.models';
import { LeaveRequestService } from './leave-requests.service';

@Component({
  selector: 'his-hr-leave-requests-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, CheckboxModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Leave Requests</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Leave Request</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="leave-request-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="leave-request-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="leave-request-type">
                Leave Type <span aria-hidden="true">*</span>
                <p-select
                  inputId="leave-request-type"
                  formControlName="leaveTypeId"
                  [options]="leaveTypeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select leave type..."
                  fluid
                />
              </label>
              <gl-input label="Start Date" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
              <gl-input label="End Date" type="date" placeholder="YYYY-MM-DD" formControlName="endDate" [required]="true" />
              <label class="master-data-page__toggle" for="leave-request-half-day">
                <p-checkbox inputId="leave-request-half-day" [binary]="true" formControlName="isHalfDay" />
                Half day (start date = end date)
              </label>
              <gl-input label="Reason" formControlName="reason" />
              <gl-input label="Attachment Document Id" formControlName="attachmentDocumentId" placeholder="optional, from Employee Documents" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Submit Request</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Requests</h2>

            <p-table [value]="requests()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Leave Type</th>
                  <th>Dates</th>
                  <th>Days</th>
                  <th>Status</th>
                  <th>Stage</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr (click)="open(r)" class="master-data-page__row">
                  <td>{{ r.employeeName }}</td>
                  <td>{{ r.leaveTypeName }}</td>
                  <td>{{ r.startDate }} – {{ r.endDate }}</td>
                  <td>{{ r.totalDays }}</td>
                  <td>{{ r.status }}</td>
                  <td>{{ r.currentStage ?? '—' }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">No leave requests yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class LeaveRequestsPage {
  private readonly leaveRequestService = inject(LeaveRequestService);
  private readonly leaveTypeService = inject(LeaveTypeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly leaveTypeOptions = computed(() =>
    this.leaveTypes().map((t) => ({ label: `${t.name} (${t.isPaid ? 'Paid' : 'Unpaid'})`, value: t.id })),
  );
  protected readonly requests = signal<LeaveRequest[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    leaveTypeId: [null as string | null, Validators.required],
    startDate: ['', Validators.required],
    endDate: ['', Validators.required],
    isHalfDay: [false],
    reason: [''],
    attachmentDocumentId: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.leaveTypeService.list(false).subscribe((types) => this.leaveTypes.set([...types]));
    this.loadRequests();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.leaveTypeId) {
      return;
    }

    this.creating.set(true);

    this.leaveRequestService
      .create(
        {
          employeeId: value.employeeId,
          leaveTypeId: value.leaveTypeId,
          startDate: value.startDate,
          endDate: value.isHalfDay ? value.startDate : value.endDate,
          isHalfDay: value.isHalfDay,
          reason: value.reason || null,
          attachmentDocumentId: value.attachmentDocumentId || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Leave request submitted.');
          this.creating.set(false);
          this.router.navigate(['/leave-requests', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to submit leave request.');
          this.creating.set(false);
        },
      });
  }

  protected open(request: LeaveRequest): void {
    this.router.navigate(['/leave-requests', request.id]);
  }

  private loadRequests(): void {
    this.leaveRequestService.list(null, null, 1, 50).subscribe((page) => this.requests.set([...page.items]));
  }
}
