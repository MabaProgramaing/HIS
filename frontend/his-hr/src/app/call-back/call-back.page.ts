import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CallBackEvent } from './call-back.models';
import { CallBackService } from './call-back.service';

@Component({
  selector: 'his-hr-call-back-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Emergency Call-Back</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Call-Back</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="call-back-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="call-back-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="call-back-called-by">
                Called By <span aria-hidden="true">*</span>
                <p-select
                  inputId="call-back-called-by"
                  formControlName="calledByEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Call Time (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" formControlName="callTime" [required]="true" />
              <gl-input label="Reason" formControlName="reason" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Record Call-Back</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Call-Backs</h2>

            @if (events().length === 0) {
              <p class="master-data-page__empty">No call-back events yet.</p>
            } @else {
              <div class="eval-page__list">
                @for (ev of events(); track ev.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(ev.id)">
                      <span>{{ ev.employeeName }}</span>
                      <span>{{ ev.callTime.substring(0, 16) }}</span>
                      <span>{{ ev.workedHours ?? '—' }}h</span>
                      <span class="eval-page__status-badge">{{ ev.status }}</span>
                    </button>

                    @if (expandedId() === ev.id) {
                      <div class="eval-page__item-body">
                        <p>Reason: {{ ev.reason }}</p>
                        <p>Called by: {{ ev.calledByEmployeeName }}</p>
                        @if (ev.arrivalAt) { <p>Arrival: {{ ev.arrivalAt.substring(0, 16) }} — Departure: {{ ev.departureAt?.substring(0, 16) }}</p> }

                        @if (ev.status === 'Pending') {
                          @if (!ev.arrivalAt) {
                            <div class="eval-page__row">
                              <gl-input label="Arrival (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="arrivalAtInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-input label="Departure (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="departureAtInput" [ngModelOptions]="{ standalone: true }" />
                            </div>
                            <div class="eval-page__row">
                              <gl-input label="Worked Hours" type="number" [(ngModel)]="workedHoursInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-input label="Compensation" type="number" [(ngModel)]="compensationInput" [ngModelOptions]="{ standalone: true }" />
                            </div>
                            <div class="eval-page__actions">
                              <gl-button [disabled]="!arrivalAtInput || !departureAtInput || !workedHoursInput" (pressed)="recordAttendance(ev)">
                                Record Attendance
                              </gl-button>
                            </div>
                          }

                          <div class="eval-page__actions">
                            <gl-button (pressed)="approve(ev)">Approve</gl-button>
                            <gl-button variant="danger" (pressed)="reject(ev)">Reject</gl-button>
                          </div>
                        }
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class CallBackPage {
  private readonly callBackService = inject(CallBackService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly events = signal<CallBackEvent[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected arrivalAtInput = '';
  protected departureAtInput = '';
  protected workedHoursInput: number | null = null;
  protected compensationInput: number | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    calledByEmployeeId: [null as string | null, Validators.required],
    callTime: ['', Validators.required],
    reason: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadEvents();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.calledByEmployeeId) {
      return;
    }

    this.creating.set(true);

    this.callBackService
      .create({ employeeId: value.employeeId, callTime: value.callTime, calledByEmployeeId: value.calledByEmployeeId, reason: value.reason }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Call-back recorded.');
          this.creating.set(false);
          this.form.reset();
          this.loadEvents();
        },
        error: () => {
          this.toastService.error('Failed to record call-back.');
          this.creating.set(false);
        },
      });
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.arrivalAtInput = '';
    this.departureAtInput = '';
    this.workedHoursInput = null;
    this.compensationInput = null;
  }

  protected recordAttendance(event: CallBackEvent): void {
    if (!this.arrivalAtInput || !this.departureAtInput || this.workedHoursInput === null) {
      return;
    }

    this.callBackService.recordAttendance(event.id, this.arrivalAtInput, this.departureAtInput, this.workedHoursInput, this.compensationInput).subscribe({
      next: () => {
        this.toastService.success('Attendance recorded.');
        this.loadEvents();
      },
      error: () => this.toastService.error('Failed to record attendance.'),
    });
  }

  protected approve(event: CallBackEvent): void {
    this.callBackService.approve(event.id).subscribe({
      next: () => {
        this.toastService.success('Call-back approved.');
        this.expandedId.set(null);
        this.loadEvents();
      },
      error: () => this.toastService.error('Failed to approve call-back.'),
    });
  }

  protected reject(event: CallBackEvent): void {
    this.callBackService.reject(event.id).subscribe({
      next: () => {
        this.toastService.success('Call-back rejected.');
        this.expandedId.set(null);
        this.loadEvents();
      },
      error: () => this.toastService.error('Failed to reject call-back.'),
    });
  }

  private loadEvents(): void {
    this.callBackService.list(null, null).subscribe((events) => this.events.set([...events]));
  }
}
