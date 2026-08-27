import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import {
  ExpiringMandatoryTraining,
  TRAINING_CATEGORIES,
  TRAINING_DELIVERY_MODES,
  TrainingComplianceRow,
  TrainingCourse,
  TrainingEnrollment,
  TrainingSession,
} from './training.models';
import { TrainingComplianceService, TrainingCourseService, TrainingSessionService } from './training.service';

type TrainingTab = 'courses' | 'sessions' | 'compliance';

@Component({
  selector: 'his-hr-training-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, CheckboxModule, TabsModule, TagModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Training</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="courses">Courses</p-tab>
            <p-tab value="sessions">Sessions</p-tab>
            <p-tab value="compliance">Compliance</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'courses') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ editingCourseId() ? 'Edit Course' : 'New Course' }}</h2>

              <form [formGroup]="courseForm" (ngSubmit)="saveCourse()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. BLS-101" />
                <gl-input label="Name" formControlName="name" [required]="true" />
                <label class="master-data-page__field" for="training-category">
                  Category <span aria-hidden="true">*</span>
                  <p-select
                    inputId="training-category"
                    formControlName="category"
                    [options]="categories"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <gl-input label="Description" formControlName="description" placeholder="optional" />
                <div class="eval-page__row">
                  <gl-input label="Duration (hours)" type="number" formControlName="durationHours" placeholder="optional" />
                  <gl-input label="Validity (months)" type="number" formControlName="validityMonths" placeholder="optional" />
                </div>
                <label class="master-data-page__toggle" for="training-is-mandatory">
                  <p-checkbox inputId="training-is-mandatory" [binary]="true" formControlName="isMandatory" />
                  Mandatory
                </label>
                <label class="master-data-page__field" for="training-facility-id">
                  Facility (blank = all facilities)
                  <p-select
                    inputId="training-facility-id"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="All facilities"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="training-org-unit-id">
                  Org Unit (blank = all org units)
                  <p-select
                    inputId="training-org-unit-id"
                    formControlName="orgUnitId"
                    [options]="courseOrgUnits()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="All org units"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <div class="master-data-page__form-actions">
                  @if (editingCourseId()) {
                    <gl-button variant="secondary" (pressed)="cancelEditCourse()">Cancel</gl-button>
                  }
                  <gl-button [loading]="savingCourse()" [disabled]="courseForm.invalid" (pressed)="saveCourse()">
                    {{ editingCourseId() ? 'Update Course' : 'Add Course' }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Courses</h2>
                <label class="master-data-page__toggle" for="training-show-inactive-courses">
                  <p-checkbox
                    inputId="training-show-inactive-courses"
                    [binary]="true"
                    [ngModel]="showInactiveCourses()"
                    (onChange)="toggleShowInactiveCourses()"
                  />
                  Show inactive
                </label>
              </div>

              <p-table [value]="courses()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Category</th>
                    <th>Mandatory</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-c>
                  <tr>
                    <td class="master-data-page__code">{{ c.code }}</td>
                    <td (click)="editCourse(c)" class="master-data-page__row">{{ c.name }}</td>
                    <td>{{ c.category }}</td>
                    <td>{{ c.isMandatory ? 'Yes' : 'No' }}</td>
                    <td><p-tag [severity]="c.isActive ? 'success' : 'secondary'" [value]="c.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleCourseActive(c)">{{ c.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">No training courses yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'sessions') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Session</h2>

              <form [formGroup]="sessionForm" (ngSubmit)="createSession()" class="master-data-page__form">
                <label class="master-data-page__field" for="training-course-id">
                  Course <span aria-hidden="true">*</span>
                  <p-select
                    inputId="training-course-id"
                    formControlName="courseId"
                    [options]="courseOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select course..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="training-delivery-mode">
                  Delivery Mode
                  <p-select
                    inputId="training-delivery-mode"
                    formControlName="deliveryMode"
                    [options]="deliveryModes"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input type="date" label="Start Date" formControlName="startDate" [required]="true" placeholder="YYYY-MM-DD" />
                  <gl-input type="date" label="End Date" formControlName="endDate" [required]="true" placeholder="YYYY-MM-DD" />
                </div>
                <gl-input label="Location" formControlName="location" placeholder="optional" />
                <gl-input label="Instructor Name" formControlName="instructorName" placeholder="optional" />
                <div class="eval-page__row">
                  <gl-input label="Capacity" type="number" formControlName="capacity" placeholder="optional" />
                  <gl-input label="Cost" type="number" formControlName="cost" placeholder="optional" />
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingSession()" [disabled]="sessionForm.invalid" (pressed)="createSession()">Create Session</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Sessions</h2>

              <p-table [value]="sessions()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Course</th>
                    <th>Mode</th>
                    <th>Period</th>
                    <th>Enrolled</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-s>
                  <tr>
                    <td (click)="selectSession(s)" class="master-data-page__row">{{ s.courseCode }} — {{ s.courseName }}</td>
                    <td>{{ s.deliveryMode }}</td>
                    <td>{{ s.startDate }} – {{ s.endDate }}</td>
                    <td>{{ s.enrolledCount }}@if (s.capacity) { / {{ s.capacity }} }</td>
                    <td>{{ s.status }}</td>
                    <td class="master-data-page__actions-col">
                      @if (s.status === 'Scheduled') {
                        <gl-button variant="ghost" (pressed)="completeSession(s)">Complete</gl-button>
                        <gl-button variant="ghost" (pressed)="cancelSession(s)">Cancel</gl-button>
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">No training sessions yet.</td></tr>
                </ng-template>
              </p-table>

              @if (selectedSessionId()) {
                <h3 class="master-data-page__card-title">Enrollments</h3>

                <form [formGroup]="enrollForm" (ngSubmit)="enrollEmployee()" class="master-data-page__form">
                  <div class="eval-page__row">
                    <label class="master-data-page__field" for="training-employee-id">
                      Employee <span aria-hidden="true">*</span>
                      <p-select
                        inputId="training-employee-id"
                        formControlName="employeeId"
                        [options]="employeeOptions()"
                        optionLabel="label"
                        optionValue="value"
                        placeholder="Select employee..."
                        [filter]="true"
                        fluid
                      />
                    </label>
                    <gl-button [loading]="enrolling()" [disabled]="enrollForm.invalid" (pressed)="enrollEmployee()">Enroll Employee</gl-button>
                  </div>
                </form>

                <p-table [value]="enrollments()" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>Employee</th>
                      <th>Status</th>
                      <th>Completion</th>
                      <th>Score</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-en>
                    <tr>
                      <td>{{ en.employeeNumber }} — {{ en.employeeName }}</td>
                      <td>{{ en.status }}</td>
                      <td>{{ en.completionDate ?? '—' }}</td>
                      <td>{{ en.score ?? '—' }}</td>
                      <td class="master-data-page__actions-col">
                        @if (en.status === 'Enrolled') {
                          <gl-button variant="ghost" (pressed)="selectEnrollment(en)">Complete/Fail</gl-button>
                          <gl-button variant="ghost" (pressed)="markNoShow(en)">No-Show</gl-button>
                          <gl-button variant="ghost" (pressed)="cancelEnrollment(en)">Cancel</gl-button>
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr><td colspan="5" class="master-data-page__empty">No enrollments yet.</td></tr>
                  </ng-template>
                </p-table>

                @if (selectedEnrollment(); as en) {
                  <h3 class="master-data-page__card-title">Complete / Fail — {{ en.employeeName }}</h3>
                  <form [formGroup]="enrollmentOutcomeForm" class="master-data-page__form">
                    <gl-input type="date" label="Completion Date" formControlName="completionDate" [required]="true" placeholder="YYYY-MM-DD" />
                    <gl-input label="Score" type="number" formControlName="score" placeholder="optional" />
                    <gl-input label="Certificate Reference (for Complete)" formControlName="certificateReference" placeholder="optional" />
                    <gl-input label="Notes (for Fail)" formControlName="notes" placeholder="optional" />
                    <div class="master-data-page__form-actions">
                      <gl-button [loading]="recordingOutcome()" [disabled]="enrollmentOutcomeForm.invalid" (pressed)="markCompleted(en)">Mark Completed</gl-button>
                      <gl-button variant="danger" [loading]="recordingOutcome()" [disabled]="enrollmentOutcomeForm.invalid" (pressed)="markFailed(en)">Mark Failed</gl-button>
                    </div>
                  </form>
                }
              }
            </section>
          </div>
        }

        @if (activeTab() === 'compliance') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Expiring Soon</h2>
              <div class="eval-page__row">
                <gl-input label="Days Ahead" type="number" [(ngModel)]="daysAheadInput" [ngModelOptions]="{ standalone: true }" />
                <gl-button (pressed)="loadExpiring()">Refresh</gl-button>
              </div>

              <p-table [value]="expiring()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Employee</th>
                    <th>Course</th>
                    <th>Last Completed</th>
                    <th>Expires</th>
                  </tr>
                </ng-template>
                <ng-template #body let-x>
                  <tr>
                    <td>{{ x.employeeNumber }} — {{ x.employeeName }}</td>
                    <td>{{ x.courseCode }} — {{ x.courseName }}</td>
                    <td>{{ x.lastCompletedDate }}</td>
                    <td>{{ x.expiryDate }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="4" class="master-data-page__empty">No expiring mandatory training found.</td></tr>
                </ng-template>
              </p-table>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Compliance Matrix</h2>
              <div class="eval-page__row">
                <label class="master-data-page__field" for="training-matrix-facility-id">
                  Facility
                  <p-select
                    inputId="training-matrix-facility-id"
                    [(ngModel)]="matrixFacilityId"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onMatrixFacilityChange($event)"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="All facilities"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="training-matrix-org-unit-id">
                  Org Unit
                  <p-select
                    inputId="training-matrix-org-unit-id"
                    [(ngModel)]="matrixOrgUnitId"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="loadMatrix()"
                    [options]="matrixOrgUnits()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="All org units"
                    [showClear]="true"
                    fluid
                  />
                </label>
              </div>

              <p-table [value]="matrix()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Employee</th>
                    <th>Courses</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.employeeNumber }} — {{ row.employeeName }}</td>
                    <td>
                      @for (c of row.courses; track c.courseId) {
                        <div>{{ c.courseCode }}: {{ c.status }}</div>
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="2" class="master-data-page__empty">No compliance data found.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class TrainingPage {
  private readonly courseService = inject(TrainingCourseService);
  private readonly sessionService = inject(TrainingSessionService);
  private readonly complianceService = inject(TrainingComplianceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly activeTab = signal<TrainingTab>('courses');
  protected readonly categories = [...TRAINING_CATEGORIES];
  protected readonly deliveryModes = [...TRAINING_DELIVERY_MODES];

  protected readonly courses = signal<TrainingCourse[]>([]);
  protected readonly courseOptions = computed(() => this.courses().map((x) => ({ label: `${x.code} — ${x.name}`, value: x.id })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly courseOrgUnits = signal<OrgUnit[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly showInactiveCourses = signal(false);
  protected readonly savingCourse = signal(false);
  protected readonly editingCourseId = signal<string | null>(null);

  protected readonly sessions = signal<TrainingSession[]>([]);
  protected readonly creatingSession = signal(false);
  protected readonly selectedSessionId = signal<string | null>(null);
  protected readonly enrollments = signal<TrainingEnrollment[]>([]);
  protected readonly enrolling = signal(false);
  protected readonly selectedEnrollment = signal<TrainingEnrollment | null>(null);
  protected readonly recordingOutcome = signal(false);

  protected readonly expiring = signal<ExpiringMandatoryTraining[]>([]);
  protected readonly matrix = signal<TrainingComplianceRow[]>([]);
  protected readonly matrixOrgUnits = signal<OrgUnit[]>([]);
  protected daysAheadInput = 90;
  protected matrixFacilityId: string | null = null;
  protected matrixOrgUnitId: string | null = null;

  protected readonly courseForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    category: [1, Validators.required],
    description: [''],
    durationHours: [null as number | null],
    validityMonths: [null as number | null],
    isMandatory: [false],
    facilityId: [null as string | null],
    orgUnitId: [null as string | null],
  });

  protected readonly sessionForm = this.formBuilder.nonNullable.group({
    courseId: [null as string | null, Validators.required],
    deliveryMode: [0],
    startDate: ['', Validators.required],
    endDate: ['', Validators.required],
    location: [''],
    instructorName: [''],
    capacity: [null as number | null],
    cost: [null as number | null],
  });

  protected readonly enrollForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
  });

  protected readonly enrollmentOutcomeForm = this.formBuilder.nonNullable.group({
    completionDate: ['', Validators.required],
    score: [null as number | null],
    certificateReference: [''],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    this.courseForm.controls.facilityId.valueChanges.subscribe((facilityId) => {
      this.courseForm.controls.orgUnitId.setValue(null);
      this.courseOrgUnits.set([]);

      if (facilityId) {
        this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.courseOrgUnits.set([...page.items]));
      }
    });

    this.loadCourses();
    this.loadSessions();
    this.loadExpiring();
  }

  protected editCourse(course: TrainingCourse): void {
    this.editingCourseId.set(course.id);
    this.courseForm.reset({
      code: course.code,
      name: course.name,
      category: this.categories.find((c) => c.name === course.category)?.value ?? 0,
      description: course.description ?? '',
      durationHours: course.durationHours,
      validityMonths: course.validityMonths,
      isMandatory: course.isMandatory,
      facilityId: course.facilityId,
      orgUnitId: course.orgUnitId,
    });
    this.courseForm.controls.code.disable();
  }

  protected cancelEditCourse(): void {
    this.editingCourseId.set(null);
    this.courseForm.reset({ category: 1, isMandatory: false });
    this.courseForm.controls.code.enable();
  }

  protected saveCourse(): void {
    if (this.courseForm.invalid) {
      return;
    }

    const value = this.courseForm.getRawValue();
    this.savingCourse.set(true);

    const onSuccess = (message: string) => {
      this.toastService.success(message);
      this.cancelEditCourse();
      this.savingCourse.set(false);
      this.loadCourses();
    };

    const onError = () => {
      this.toastService.error('Failed to save course.');
      this.savingCourse.set(false);
    };

    const editingCourseId = this.editingCourseId();

    if (editingCourseId) {
      this.courseService
        .update({
          id: editingCourseId,
          name: value.name,
          category: value.category,
          description: value.description || null,
          durationHours: value.durationHours,
          isMandatory: value.isMandatory,
          validityMonths: value.validityMonths,
          positionId: null,
          jobId: null,
          orgUnitId: value.orgUnitId,
          facilityId: value.facilityId,
        })
        .subscribe({ next: () => onSuccess('Course updated.'), error: onError });
    } else {
      this.courseService
        .create(
          {
            code: value.code,
            name: value.name,
            category: value.category,
            description: value.description || null,
            durationHours: value.durationHours,
            isMandatory: value.isMandatory,
            validityMonths: value.validityMonths,
            positionId: null,
            jobId: null,
            orgUnitId: value.orgUnitId,
            facilityId: value.facilityId,
          },
          crypto.randomUUID(),
        )
        .subscribe({ next: () => onSuccess('Course created.'), error: onError });
    }
  }

  protected toggleCourseActive(course: TrainingCourse): void {
    const request$ = course.isActive ? this.courseService.deactivate(course.id) : this.courseService.activate(course.id);

    request$.subscribe({
      next: () => {
        this.toastService.success(course.isActive ? 'Course deactivated.' : 'Course activated.');
        this.loadCourses();
      },
      error: () => this.toastService.error('Failed to update course status.'),
    });
  }

  protected toggleShowInactiveCourses(): void {
    this.showInactiveCourses.update((v) => !v);
    this.loadCourses();
  }

  private loadCourses(): void {
    this.courseService.list(null, null, this.showInactiveCourses() ? null : true).subscribe((page) => this.courses.set([...page.items]));
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as TrainingTab);
    }
  }

  protected createSession(): void {
    if (this.sessionForm.invalid) {
      return;
    }

    const value = this.sessionForm.getRawValue();

    if (!value.courseId) {
      return;
    }

    this.creatingSession.set(true);

    this.sessionService.create({ ...value, courseId: value.courseId }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Session created.');
        this.sessionForm.reset({ deliveryMode: 0 });
        this.creatingSession.set(false);
        this.loadSessions();
      },
      error: () => {
        this.toastService.error('Failed to create session.');
        this.creatingSession.set(false);
      },
    });
  }

  protected completeSession(session: TrainingSession): void {
    this.sessionService.complete(session.id).subscribe({
      next: () => {
        this.toastService.success('Session completed.');
        this.loadSessions();
      },
      error: () => this.toastService.error('That action is not valid right now.'),
    });
  }

  protected cancelSession(session: TrainingSession): void {
    this.sessionService.cancel(session.id).subscribe({
      next: () => {
        this.toastService.success('Session cancelled.');
        this.loadSessions();
      },
      error: () => this.toastService.error('That action is not valid right now.'),
    });
  }

  protected selectSession(session: TrainingSession): void {
    this.selectedSessionId.set(session.id);
    this.selectedEnrollment.set(null);
    this.loadEnrollments();
  }

  protected enrollEmployee(): void {
    if (this.enrollForm.invalid) {
      return;
    }

    const value = this.enrollForm.getRawValue();
    const sessionId = this.selectedSessionId();

    if (!value.employeeId || !sessionId) {
      return;
    }

    this.enrolling.set(true);

    this.sessionService.enroll(sessionId, value.employeeId).subscribe({
      next: () => {
        this.toastService.success('Employee enrolled.');
        this.enrollForm.reset();
        this.enrolling.set(false);
        this.loadEnrollments();
        this.loadSessions();
      },
      error: () => {
        this.toastService.error('Failed to enroll employee. The session may be full.');
        this.enrolling.set(false);
      },
    });
  }

  protected selectEnrollment(enrollment: TrainingEnrollment): void {
    this.selectedEnrollment.set(enrollment);
    this.enrollmentOutcomeForm.reset();
  }

  protected markCompleted(enrollment: TrainingEnrollment): void {
    if (this.enrollmentOutcomeForm.invalid) {
      return;
    }

    const value = this.enrollmentOutcomeForm.getRawValue();
    this.recordingOutcome.set(true);

    this.sessionService
      .completeEnrollment(enrollment.id, { completionDate: value.completionDate, score: value.score, certificateReference: value.certificateReference || null })
      .subscribe({
        next: () => {
          this.toastService.success('Enrollment marked completed.');
          this.recordingOutcome.set(false);
          this.selectedEnrollment.set(null);
          this.loadEnrollments();
        },
        error: () => {
          this.toastService.error('Failed to record outcome.');
          this.recordingOutcome.set(false);
        },
      });
  }

  protected markFailed(enrollment: TrainingEnrollment): void {
    if (this.enrollmentOutcomeForm.invalid) {
      return;
    }

    const value = this.enrollmentOutcomeForm.getRawValue();
    this.recordingOutcome.set(true);

    this.sessionService.failEnrollment(enrollment.id, { completionDate: value.completionDate, score: value.score, notes: value.notes || null }).subscribe({
      next: () => {
        this.toastService.success('Enrollment marked failed.');
        this.recordingOutcome.set(false);
        this.selectedEnrollment.set(null);
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error('Failed to record outcome.');
        this.recordingOutcome.set(false);
      },
    });
  }

  protected markNoShow(enrollment: TrainingEnrollment): void {
    this.sessionService.markEnrollmentNoShow(enrollment.id).subscribe({
      next: () => {
        this.toastService.success('Enrollment marked no-show.');
        this.loadEnrollments();
      },
      error: () => this.toastService.error('Failed to update enrollment.'),
    });
  }

  protected cancelEnrollment(enrollment: TrainingEnrollment): void {
    this.sessionService.cancelEnrollment(enrollment.id).subscribe({
      next: () => {
        this.toastService.success('Enrollment cancelled.');
        this.loadEnrollments();
        this.loadSessions();
      },
      error: () => this.toastService.error('Failed to cancel enrollment.'),
    });
  }

  private loadSessions(): void {
    this.sessionService.list(null, null, null).subscribe((page) => this.sessions.set([...page.items]));
  }

  private loadEnrollments(): void {
    const sessionId = this.selectedSessionId();

    if (!sessionId) {
      return;
    }

    this.sessionService.listEnrollmentsForSession(sessionId, null).subscribe((page) => this.enrollments.set([...page.items]));
  }

  protected loadExpiring(): void {
    this.complianceService.expiringMandatory(this.daysAheadInput).subscribe((page) => this.expiring.set([...page.items]));
  }

  protected onMatrixFacilityChange(facilityId: string | null): void {
    this.matrixOrgUnitId = null;
    this.matrixOrgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.matrixOrgUnits.set([...page.items]));
    }

    this.loadMatrix();
  }

  protected loadMatrix(): void {
    this.complianceService.matrix(this.matrixOrgUnitId, this.matrixFacilityId).subscribe((page) => this.matrix.set([...page.items]));
  }
}
