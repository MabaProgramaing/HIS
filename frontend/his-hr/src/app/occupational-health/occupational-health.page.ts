import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { FITNESS_FOR_WORK_STATUSES, OCCUPATIONAL_ASSESSMENT_TYPES, OccupationalHealthAssessment } from './occupational-health.models';
import { OccupationalHealthService } from './occupational-health.service';

type OccupationalHealthTab = 'all' | 'due';
type RowActionKind = 'complete' | 'cancel';

@Component({
  selector: 'his-hr-occupational-health-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Occupational Health</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Schedule Assessment</h2>

            <form [formGroup]="form" (ngSubmit)="schedule()" class="master-data-page__form">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Assessment Type
                <select class="master-data-page__select" formControlName="assessmentType">
                  @for (t of assessmentTypes; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>

              <gl-input type="date" label="Scheduled Date" formControlName="scheduledDate" [required]="true" placeholder="YYYY-MM-DD" />
              <gl-input label="Notes" formControlName="notes" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="scheduling()" [disabled]="form.invalid" (pressed)="schedule()">Schedule</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Assessments</h2>

            <div class="master-data-page__tabs" role="tablist">
              <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'all'" (click)="setTab('all')">
                All
              </button>
              <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'due'" (click)="setTab('due')">
                Due Soon
              </button>
            </div>

            @if (activeTab() === 'due') {
              <div class="eval-page__row">
                <gl-input label="Days Ahead" type="number" [(ngModel)]="daysAheadInput" [ngModelOptions]="{ standalone: true }" (ngModelChange)="loadAssessments()" />
              </div>
            }

            @if (assessments().length === 0) {
              <p class="master-data-page__empty">No assessments found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Type</th>
                      <th>Scheduled</th>
                      <th>Status</th>
                      <th>Fitness</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (a of assessments(); track a.id) {
                      <tr>
                        <td>{{ a.employeeName }}</td>
                        <td>{{ a.assessmentType }}</td>
                        <td>{{ a.scheduledDate }}</td>
                        <td>{{ a.status }}</td>
                        <td>{{ a.fitnessStatus ?? '—' }}</td>
                        <td class="master-data-page__actions-col">
                          @if (activeRowId() === a.id && activeActionKind() === 'complete') {
                            <div class="contract-form__row">
                              <label class="master-data-page__field">
                                Fitness Status
                                <select class="master-data-page__select" [(ngModel)]="fitnessStatusInput" [ngModelOptions]="{ standalone: true }">
                                  @for (s of fitnessStatuses; track s.value) {
                                    <option [ngValue]="s.value">{{ s.label }}</option>
                                  }
                                </select>
                              </label>
                              <gl-input label="Conducted By" [(ngModel)]="conductedByInput" [ngModelOptions]="{ standalone: true }" [required]="true" />
                              @if (fitnessStatusInput === 2) {
                                <gl-input label="Restriction Details" [(ngModel)]="restrictionDetailsInput" [ngModelOptions]="{ standalone: true }" />
                                <gl-input type="date" label="Restriction Start" [(ngModel)]="restrictionStartDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                                <gl-input label="Restriction End" [(ngModel)]="restrictionEndDateInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                              }
                              <gl-input label="Next Due Date" [(ngModel)]="nextAssessmentDueDateInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                              <gl-button [loading]="actionLoading()" [disabled]="!conductedByInput" (pressed)="completeAssessment(a)">Save</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelRowAction()">Cancel</gl-button>
                            </div>
                          } @else if (activeRowId() === a.id && activeActionKind() === 'cancel') {
                            <div class="contract-form__row">
                              <gl-input label="Cancellation Reason" [(ngModel)]="cancellationReasonInput" [ngModelOptions]="{ standalone: true }" [required]="true" />
                              <gl-button variant="danger" [loading]="actionLoading()" [disabled]="!cancellationReasonInput" (pressed)="cancelAssessment(a)">Confirm Cancel</gl-button>
                              <gl-button variant="secondary" (pressed)="cancelRowAction()">Back</gl-button>
                            </div>
                          } @else if (a.status === 'Scheduled') {
                            <gl-button variant="ghost" (pressed)="startComplete(a)">Complete</gl-button>
                            <gl-button variant="ghost" (pressed)="startCancel(a)">Cancel</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class OccupationalHealthPage {
  private readonly occupationalHealthService = inject(OccupationalHealthService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assessmentTypes = OCCUPATIONAL_ASSESSMENT_TYPES;
  protected readonly fitnessStatuses = FITNESS_FOR_WORK_STATUSES;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly assessments = signal<OccupationalHealthAssessment[]>([]);
  protected readonly scheduling = signal(false);
  protected readonly activeTab = signal<OccupationalHealthTab>('all');
  protected readonly activeRowId = signal<string | null>(null);
  protected readonly activeActionKind = signal<RowActionKind | null>(null);
  protected readonly actionLoading = signal(false);

  protected daysAheadInput = 90;
  protected fitnessStatusInput = 0;
  protected conductedByInput = '';
  protected restrictionDetailsInput = '';
  protected restrictionStartDateInput = '';
  protected restrictionEndDateInput = '';
  protected nextAssessmentDueDateInput = '';
  protected cancellationReasonInput = '';

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    assessmentType: [0],
    scheduledDate: ['', Validators.required],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadAssessments();
  }

  protected setTab(tab: OccupationalHealthTab): void {
    this.activeTab.set(tab);
    this.loadAssessments();
  }

  protected schedule(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.scheduling.set(true);

    this.occupationalHealthService
      .schedule(
        { employeeId: value.employeeId, assessmentType: value.assessmentType, scheduledDate: value.scheduledDate, notes: value.notes || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Assessment scheduled.');
          this.form.reset({ assessmentType: 0 });
          this.scheduling.set(false);
          this.loadAssessments();
        },
        error: () => {
          this.toastService.error('Failed to schedule assessment.');
          this.scheduling.set(false);
        },
      });
  }

  protected startComplete(assessment: OccupationalHealthAssessment): void {
    this.activeRowId.set(assessment.id);
    this.activeActionKind.set('complete');
    this.fitnessStatusInput = 0;
    this.conductedByInput = '';
    this.restrictionDetailsInput = '';
    this.restrictionStartDateInput = '';
    this.restrictionEndDateInput = '';
    this.nextAssessmentDueDateInput = '';
  }

  protected startCancel(assessment: OccupationalHealthAssessment): void {
    this.activeRowId.set(assessment.id);
    this.activeActionKind.set('cancel');
    this.cancellationReasonInput = '';
  }

  protected cancelRowAction(): void {
    this.activeRowId.set(null);
    this.activeActionKind.set(null);
  }

  protected completeAssessment(assessment: OccupationalHealthAssessment): void {
    if (!this.conductedByInput) {
      return;
    }

    this.actionLoading.set(true);

    this.occupationalHealthService
      .complete(
        assessment.id,
        this.fitnessStatusInput,
        this.conductedByInput,
        this.fitnessStatusInput === 2 ? this.restrictionDetailsInput || null : null,
        this.fitnessStatusInput === 2 ? this.restrictionStartDateInput || null : null,
        this.fitnessStatusInput === 2 ? this.restrictionEndDateInput || null : null,
        this.nextAssessmentDueDateInput || null,
      )
      .subscribe({
        next: () => {
          this.toastService.success('Assessment completed.');
          this.actionLoading.set(false);
          this.cancelRowAction();
          this.loadAssessments();
        },
        error: () => {
          this.toastService.error('Failed to complete assessment.');
          this.actionLoading.set(false);
        },
      });
  }

  protected cancelAssessment(assessment: OccupationalHealthAssessment): void {
    if (!this.cancellationReasonInput) {
      return;
    }

    this.actionLoading.set(true);

    this.occupationalHealthService.cancel(assessment.id, this.cancellationReasonInput).subscribe({
      next: () => {
        this.toastService.success('Assessment cancelled.');
        this.actionLoading.set(false);
        this.cancelRowAction();
        this.loadAssessments();
      },
      error: () => {
        this.toastService.error('Failed to cancel assessment.');
        this.actionLoading.set(false);
      },
    });
  }

  protected loadAssessments(): void {
    if (this.activeTab() === 'due') {
      this.occupationalHealthService.listDue(this.daysAheadInput || 90, 1, 50).subscribe((page) => this.assessments.set([...page.items]));
    } else {
      this.occupationalHealthService.list(null, 1, 50).subscribe((page) => this.assessments.set([...page.items]));
    }
  }
}
