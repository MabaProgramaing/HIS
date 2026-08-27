import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { OnCallActivation, OnCallAssignment, ON_CALL_TYPES } from './on-call.models';
import { OnCallService } from './on-call.service';

@Component({
  selector: 'his-hr-on-call-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>On-Call Management</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New On-Call Assignment</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="on-call-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="on-call-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="on-call-facility">
                Facility
                <p-select
                  inputId="on-call-facility"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="selectedFacilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                  placeholder="Select facility..."
                  [showClear]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="on-call-org-unit">
                Org Unit <span aria-hidden="true">*</span>
                <p-select
                  inputId="on-call-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select org unit..."
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="on-call-type">
                Type <span aria-hidden="true">*</span>
                <p-select
                  inputId="on-call-type"
                  formControlName="type"
                  [options]="types"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input label="Scheduled Start (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" formControlName="scheduledStart" [required]="true" />
              <gl-input label="Scheduled End (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" formControlName="scheduledEnd" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Schedule On-Call</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Assignments</h2>

            <div class="eval-page__row">
              <gl-input label="From" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="dateFromFilter" [ngModelOptions]="{ standalone: true }" />
              <gl-input label="To" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="dateToFilter" [ngModelOptions]="{ standalone: true }" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button variant="secondary" (pressed)="loadAssignments()">Apply Filter</gl-button>
            </div>

            @if (assignments().length === 0) {
              <p class="master-data-page__empty">No on-call assignments for this range.</p>
            } @else {
              <div class="eval-page__list">
                @for (a of assignments(); track a.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(a)">
                      <span>{{ a.employeeName }}</span>
                      <span>{{ a.type }} — {{ a.orgUnitName }}</span>
                      <span>{{ a.scheduledStart.substring(0, 16) }} – {{ a.scheduledEnd.substring(11, 16) }}</span>
                      <span></span>
                    </button>

                    @if (expandedId() === a.id) {
                      <div class="eval-page__item-body">
                        @if (activations().length === 0) {
                          <p class="master-data-page__empty">No calls recorded yet.</p>
                        } @else {
                          @for (act of activations(); track act.id) {
                            <p>
                              Call: {{ act.callTime.substring(0, 16) }} · Response: {{ act.responseTime ? act.responseTime.substring(11, 16) : '—' }} ·
                              Arrival: {{ act.arrivalTime ? act.arrivalTime.substring(11, 16) : '—' }} ·
                              Duration: {{ act.workDurationMinutes ?? '—' }}m · Allowance: {{ act.allowance ?? '—' }}
                            </p>
                          }
                        }

                        <div class="eval-page__row">
                          <gl-input label="Call Time (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="newCallTimeInput" [ngModelOptions]="{ standalone: true }" />
                        </div>
                        <div class="eval-page__actions">
                          <gl-button [disabled]="!newCallTimeInput" (pressed)="recordCall(a)">Record Call</gl-button>
                        </div>

                        @if (activations().length > 0) {
                          <div class="eval-page__row">
                            <gl-input label="Response Time (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="responseTimeInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button variant="secondary" [disabled]="!responseTimeInput" (pressed)="recordResponse()">Record Response</gl-button>
                          </div>

                          <div class="eval-page__row">
                            <gl-input label="Arrival Time (UTC)" type="text" placeholder="YYYY-MM-DDTHH:mm:ssZ" [(ngModel)]="arrivalTimeInput" [ngModelOptions]="{ standalone: true }" />
                            <gl-input label="Work Duration (minutes)" type="number" [(ngModel)]="workDurationInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <gl-input label="Allowance" type="number" [(ngModel)]="allowanceInput" [ngModelOptions]="{ standalone: true }" />
                          <div class="eval-page__actions">
                            <gl-button [disabled]="!arrivalTimeInput" (pressed)="recordArrival()">Record Arrival</gl-button>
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
export class OnCallPage {
  private readonly onCallService = inject(OnCallService);
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly types = [...ON_CALL_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly selectedFacilityId = signal<string | null>(null);
  protected readonly assignments = signal<OnCallAssignment[]>([]);
  protected readonly activations = signal<OnCallActivation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected dateFromFilter: string;
  protected dateToFilter: string;

  protected newCallTimeInput = '';
  protected responseTimeInput = '';
  protected arrivalTimeInput = '';
  protected workDurationInput: number | null = null;
  protected allowanceInput: number | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    type: [1, Validators.required],
    scheduledStart: ['', Validators.required],
    scheduledEnd: ['', Validators.required],
  });

  constructor() {
    const today = new Date();
    const thirtyDaysAhead = new Date(today);
    thirtyDaysAhead.setDate(today.getDate() + 30);

    this.dateFromFilter = today.toISOString().substring(0, 10);
    this.dateToFilter = thirtyDaysAhead.toISOString().substring(0, 10);

    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadAssignments();
  }

  protected onFacilityChange(facilityId: string | null | undefined): void {
    facilityId = facilityId ?? null;
    this.selectedFacilityId.set(facilityId);
    this.form.controls.orgUnitId.setValue(null);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    } else {
      this.orgUnits.set([]);
    }
  }

  protected loadAssignments(): void {
    this.onCallService.listAssignments(null, null, this.dateFromFilter, this.dateToFilter).subscribe((assignments) => this.assignments.set([...assignments]));
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.orgUnitId) {
      return;
    }

    this.creating.set(true);

    this.onCallService
      .createAssignment(
        { employeeId: value.employeeId, orgUnitId: value.orgUnitId, type: value.type, scheduledStart: value.scheduledStart, scheduledEnd: value.scheduledEnd },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('On-call assignment scheduled.');
          this.creating.set(false);
          this.form.reset({ type: 1 });
          this.loadAssignments();
        },
        error: () => {
          this.toastService.error('Failed to schedule on-call assignment.');
          this.creating.set(false);
        },
      });
  }

  protected toggleExpanded(assignment: OnCallAssignment): void {
    this.expandedId.set(this.expandedId() === assignment.id ? null : assignment.id);
    this.resetActivationInputs();

    if (this.expandedId()) {
      this.onCallService.listActivations(assignment.id).subscribe((activations) => this.activations.set([...activations]));
    } else {
      this.activations.set([]);
    }
  }

  protected recordCall(assignment: OnCallAssignment): void {
    if (!this.newCallTimeInput) {
      return;
    }

    this.onCallService.createActivation(assignment.id, this.newCallTimeInput, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Call recorded.');
        this.newCallTimeInput = '';
        this.onCallService.listActivations(assignment.id).subscribe((activations) => this.activations.set([...activations]));
      },
      error: () => this.toastService.error('Failed to record call.'),
    });
  }

  protected recordResponse(): void {
    const activation = this.activations()[this.activations().length - 1];

    if (!activation || !this.responseTimeInput) {
      return;
    }

    this.onCallService.recordResponse(activation.id, this.responseTimeInput).subscribe({
      next: () => {
        this.toastService.success('Response recorded.');
        this.responseTimeInput = '';
        this.onCallService.listActivations(activation.onCallAssignmentId).subscribe((activations) => this.activations.set([...activations]));
      },
      error: () => this.toastService.error('Failed to record response.'),
    });
  }

  protected recordArrival(): void {
    const activation = this.activations()[this.activations().length - 1];

    if (!activation || !this.arrivalTimeInput) {
      return;
    }

    this.onCallService.recordArrival(activation.id, this.arrivalTimeInput, this.workDurationInput, this.allowanceInput).subscribe({
      next: () => {
        this.toastService.success('Arrival recorded.');
        this.arrivalTimeInput = '';
        this.workDurationInput = null;
        this.allowanceInput = null;
        this.onCallService.listActivations(activation.onCallAssignmentId).subscribe((activations) => this.activations.set([...activations]));
      },
      error: () => this.toastService.error('Failed to record arrival.'),
    });
  }

  private resetActivationInputs(): void {
    this.newCallTimeInput = '';
    this.responseTimeInput = '';
    this.arrivalTimeInput = '';
    this.workDurationInput = null;
    this.allowanceInput = null;
  }
}
