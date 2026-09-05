import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  TRAINING_COMPLIANCE_STATUSES,
  TRAINING_DELIVERY_MODES,
  TRAINING_ENROLLMENT_STATUSES,
  TRAINING_SESSION_STATUSES,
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
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    SelectModule,
    TableModule,
    CheckboxModule,
    TabsModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'training.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="courses">{{ 'training.tabs.courses' | translate }}</p-tab>
            <p-tab value="sessions">{{ 'training.tabs.sessions' | translate }}</p-tab>
            <p-tab value="compliance">{{ 'training.tabs.compliance' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'courses') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ (editingCourseId() ? 'training.courses.editTitle' : 'training.courses.newTitle') | translate }}</h2>

              <form [formGroup]="courseForm" (ngSubmit)="saveCourse()" class="master-data-page__form">
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. BLS-101" />
                <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />
                <label class="master-data-page__field" for="training-category">
                  {{ 'training.courses.category' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="training-category"
                    formControlName="category"
                    [options]="categories()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <gl-input [label]="'training.courses.description' | translate" formControlName="description" [placeholder]="'training.optionalPlaceholder' | translate" />
                <div class="eval-page__row">
                  <gl-input [label]="'training.courses.durationHours' | translate" type="number" formControlName="durationHours" [placeholder]="'training.optionalPlaceholder' | translate" />
                  <gl-input [label]="'training.courses.validityMonths' | translate" type="number" formControlName="validityMonths" [placeholder]="'training.optionalPlaceholder' | translate" />
                </div>
                <label class="master-data-page__toggle" for="training-is-mandatory">
                  <p-checkbox inputId="training-is-mandatory" [binary]="true" formControlName="isMandatory" />
                  {{ 'training.courses.mandatory' | translate }}
                </label>
                <label class="master-data-page__field" for="training-facility-id">
                  {{ 'training.courses.facility' | translate }}
                  <p-select
                    inputId="training-facility-id"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'training.allFacilitiesPlaceholder' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="training-org-unit-id">
                  {{ 'training.courses.orgUnit' | translate }}
                  <p-select
                    inputId="training-org-unit-id"
                    formControlName="orgUnitId"
                    [options]="courseOrgUnits()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'training.allOrgUnitsPlaceholder' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <div class="master-data-page__form-actions">
                  @if (editingCourseId()) {
                    <gl-button variant="secondary" (pressed)="cancelEditCourse()">{{ 'common.cancel' | translate }}</gl-button>
                  }
                  <gl-button [loading]="savingCourse()" [disabled]="courseForm.invalid" (pressed)="saveCourse()">
                    {{ (editingCourseId() ? 'training.courses.updateButton' : 'training.courses.addButton') | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'training.courses.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle" for="training-show-inactive-courses">
                  <p-checkbox
                    inputId="training-show-inactive-courses"
                    [binary]="true"
                    [ngModel]="showInactiveCourses()"
                    (onChange)="toggleShowInactiveCourses()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              <p-table [value]="courses()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'training.courses.category' | translate }}</th>
                    <th>{{ 'training.courses.mandatory' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-c>
                  <tr>
                    <td class="master-data-page__code">{{ c.code }}</td>
                    <td (click)="editCourse(c)" class="master-data-page__row">{{ c.name }}</td>
                    <td>{{ categoryLabel(c.category) }}</td>
                    <td>{{ (c.isMandatory ? 'training.courses.yes' : 'training.courses.no') | translate }}</td>
                    <td><p-tag [severity]="c.isActive ? 'success' : 'secondary'" [value]="(c.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleCourseActive(c)">{{ (c.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">{{ 'training.courses.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'sessions') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'training.sessions.newTitle' | translate }}</h2>

              <form [formGroup]="sessionForm" (ngSubmit)="createSession()" class="master-data-page__form">
                <label class="master-data-page__field" for="training-course-id">
                  {{ 'training.sessions.course' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="training-course-id"
                    formControlName="courseId"
                    [options]="courseOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'training.sessions.selectCoursePlaceholder' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="training-delivery-mode">
                  {{ 'training.sessions.deliveryMode' | translate }}
                  <p-select
                    inputId="training-delivery-mode"
                    formControlName="deliveryMode"
                    [options]="deliveryModes()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input type="date" [label]="'training.sessions.startDate' | translate" formControlName="startDate" [required]="true" placeholder="YYYY-MM-DD" />
                  <gl-input type="date" [label]="'training.sessions.endDate' | translate" formControlName="endDate" [required]="true" placeholder="YYYY-MM-DD" />
                </div>
                <gl-input [label]="'training.sessions.location' | translate" formControlName="location" [placeholder]="'training.optionalPlaceholder' | translate" />
                <gl-input [label]="'training.sessions.instructorName' | translate" formControlName="instructorName" [placeholder]="'training.optionalPlaceholder' | translate" />
                <div class="eval-page__row">
                  <gl-input [label]="'training.sessions.capacity' | translate" type="number" formControlName="capacity" [placeholder]="'training.optionalPlaceholder' | translate" />
                  <gl-input [label]="'training.sessions.cost' | translate" type="number" formControlName="cost" [placeholder]="'training.optionalPlaceholder' | translate" />
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingSession()" [disabled]="sessionForm.invalid" (pressed)="createSession()">{{ 'training.sessions.createButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'training.sessions.listTitle' | translate }}</h2>

              <p-table [value]="sessions()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'training.sessions.course' | translate }}</th>
                    <th>{{ 'training.sessions.columnMode' | translate }}</th>
                    <th>{{ 'training.sessions.columnPeriod' | translate }}</th>
                    <th>{{ 'training.sessions.columnEnrolled' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-s>
                  <tr>
                    <td (click)="selectSession(s)" class="master-data-page__row">{{ s.courseCode }} — {{ s.courseName }}</td>
                    <td>{{ deliveryModeLabel(s.deliveryMode) }}</td>
                    <td>{{ s.startDate }} – {{ s.endDate }}</td>
                    <td>{{ s.enrolledCount }}@if (s.capacity) { / {{ s.capacity }} }</td>
                    <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(s.status)">{{ sessionStatusLabel(s.status) }}</span></td>
                    <td class="master-data-page__actions-col">
                      @if (s.status === 'Scheduled') {
                        <gl-button variant="ghost" (pressed)="completeSession(s)">{{ 'training.sessions.completeButton' | translate }}</gl-button>
                        <gl-button variant="ghost" (pressed)="cancelSession(s)">{{ 'common.cancel' | translate }}</gl-button>
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">{{ 'training.sessions.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>

              @if (selectedSessionId()) {
                <h3 class="master-data-page__card-title">{{ 'training.sessions.enrollmentsTitle' | translate }}</h3>

                <form [formGroup]="enrollForm" (ngSubmit)="enrollEmployee()" class="master-data-page__form">
                  <div class="eval-page__row">
                    <label class="master-data-page__field" for="training-employee-id">
                      {{ 'training.sessions.employee' | translate }} <span aria-hidden="true">*</span>
                      <p-select
                        inputId="training-employee-id"
                        formControlName="employeeId"
                        [options]="employeeOptions()"
                        optionLabel="label"
                        optionValue="value"
                        [placeholder]="'training.sessions.selectEmployeePlaceholder' | translate"
                        [filter]="true"
                        fluid
                      />
                    </label>
                    <gl-button [loading]="enrolling()" [disabled]="enrollForm.invalid" (pressed)="enrollEmployee()">{{ 'training.sessions.enrollButton' | translate }}</gl-button>
                  </div>
                </form>

                <p-table [value]="enrollments()" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'training.sessions.employee' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th>{{ 'training.sessions.columnCompletion' | translate }}</th>
                      <th>{{ 'training.sessions.score' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-en>
                    <tr>
                      <td>{{ en.employeeNumber }} — {{ en.employeeName }}</td>
                      <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(en.status)">{{ enrollmentStatusLabel(en.status) }}</span></td>
                      <td>{{ en.completionDate ?? '—' }}</td>
                      <td>{{ en.score ?? '—' }}</td>
                      <td class="master-data-page__actions-col">
                        @if (en.status === 'Enrolled') {
                          <gl-button variant="ghost" (pressed)="selectEnrollment(en)">{{ 'training.sessions.completeFailButton' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="markNoShow(en)">{{ 'training.sessions.noShowButton' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="cancelEnrollment(en)">{{ 'common.cancel' | translate }}</gl-button>
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr><td colspan="5" class="master-data-page__empty">{{ 'training.sessions.emptyEnrollments' | translate }}</td></tr>
                  </ng-template>
                </p-table>

                @if (selectedEnrollment(); as en) {
                  <h3 class="master-data-page__card-title">{{ translate.instant('training.sessions.outcomeTitle', { name: en.employeeName }) }}</h3>
                  <form [formGroup]="enrollmentOutcomeForm" class="master-data-page__form">
                    <gl-input type="date" [label]="'training.sessions.completionDate' | translate" formControlName="completionDate" [required]="true" placeholder="YYYY-MM-DD" />
                    <gl-input [label]="'training.sessions.score' | translate" type="number" formControlName="score" [placeholder]="'training.optionalPlaceholder' | translate" />
                    <gl-input [label]="'training.sessions.certificateReference' | translate" formControlName="certificateReference" [placeholder]="'training.optionalPlaceholder' | translate" />
                    <gl-input [label]="'training.sessions.notesForFail' | translate" formControlName="notes" [placeholder]="'training.optionalPlaceholder' | translate" />
                    <div class="master-data-page__form-actions">
                      <gl-button [loading]="recordingOutcome()" [disabled]="enrollmentOutcomeForm.invalid" (pressed)="markCompleted(en)">{{ 'training.sessions.markCompletedButton' | translate }}</gl-button>
                      <gl-button variant="danger" [loading]="recordingOutcome()" [disabled]="enrollmentOutcomeForm.invalid" (pressed)="markFailed(en)">{{ 'training.sessions.markFailedButton' | translate }}</gl-button>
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
              <h2 class="master-data-page__card-title">{{ 'training.compliance.expiringTitle' | translate }}</h2>
              <div class="eval-page__row">
                <gl-input [label]="'training.compliance.daysAhead' | translate" type="number" [(ngModel)]="daysAheadInput" [ngModelOptions]="{ standalone: true }" />
                <gl-button (pressed)="loadExpiring()">{{ 'training.compliance.refreshButton' | translate }}</gl-button>
              </div>

              <p-table [value]="expiring()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'training.compliance.columnEmployee' | translate }}</th>
                    <th>{{ 'training.compliance.columnCourse' | translate }}</th>
                    <th>{{ 'training.compliance.columnLastCompleted' | translate }}</th>
                    <th>{{ 'training.compliance.columnExpires' | translate }}</th>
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
                  <tr><td colspan="4" class="master-data-page__empty">{{ 'training.compliance.emptyExpiring' | translate }}</td></tr>
                </ng-template>
              </p-table>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'training.compliance.matrixTitle' | translate }}</h2>
              <div class="eval-page__row">
                <label class="master-data-page__field" for="training-matrix-facility-id">
                  {{ 'common.facility' | translate }}
                  <p-select
                    inputId="training-matrix-facility-id"
                    [(ngModel)]="matrixFacilityId"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onMatrixFacilityChange($event)"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'training.allFacilitiesPlaceholder' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="training-matrix-org-unit-id">
                  {{ 'training.orgUnit' | translate }}
                  <p-select
                    inputId="training-matrix-org-unit-id"
                    [(ngModel)]="matrixOrgUnitId"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="loadMatrix()"
                    [options]="matrixOrgUnits()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'training.allOrgUnitsPlaceholder' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
              </div>

              <p-table [value]="matrix()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'training.compliance.columnEmployee' | translate }}</th>
                    <th>{{ 'training.compliance.columnCourses' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.employeeNumber }} — {{ row.employeeName }}</td>
                    <td>
                      @for (c of row.courses; track c.courseId) {
                        <div>{{ c.courseCode }}: <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(c.status)">{{ complianceStatusLabel(c.status) }}</span></div>
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="2" class="master-data-page__empty">{{ 'training.compliance.emptyMatrix' | translate }}</td></tr>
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
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly activeTab = signal<TrainingTab>('courses');
  protected readonly categories = computed(() => {
    this.translate.currentLang();
    return TRAINING_CATEGORIES.map((c) => ({ value: c.value, name: c.name, label: this.translate.instant(`training.courses.categories.${c.translationKey}`) }));
  });
  protected readonly deliveryModes = computed(() => {
    this.translate.currentLang();
    return TRAINING_DELIVERY_MODES.map((m) => ({ value: m.value, name: m.name, label: this.translate.instant(`training.deliveryModes.${m.translationKey}`) }));
  });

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

  protected categoryLabel(name: string): string {
    const category = TRAINING_CATEGORIES.find((c) => c.name === name);
    return category ? this.translate.instant(`training.courses.categories.${category.translationKey}`) : name;
  }

  protected deliveryModeLabel(name: string): string {
    const mode = TRAINING_DELIVERY_MODES.find((m) => m.name === name);
    return mode ? this.translate.instant(`training.deliveryModes.${mode.translationKey}`) : name;
  }

  protected sessionStatusLabel(name: string): string {
    const status = TRAINING_SESSION_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`training.sessions.statuses.${status.translationKey}`) : name;
  }

  protected enrollmentStatusLabel(name: string): string {
    const status = TRAINING_ENROLLMENT_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`training.sessions.enrollmentStatuses.${status.translationKey}`) : name;
  }

  protected complianceStatusLabel(name: string): string {
    const status = TRAINING_COMPLIANCE_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`training.compliance.statuses.${status.translationKey}`) : name;
  }

  protected editCourse(course: TrainingCourse): void {
    this.editingCourseId.set(course.id);
    this.courseForm.reset({
      code: course.code,
      name: course.name,
      category: this.categories().find((c) => c.name === course.category)?.value ?? 0,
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
      this.toastService.error(this.translate.instant('training.courses.toast.saveFailed'));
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
        .subscribe({ next: () => onSuccess(this.translate.instant('training.courses.toast.updated')), error: onError });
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
        .subscribe({ next: () => onSuccess(this.translate.instant('training.courses.toast.created')), error: onError });
    }
  }

  protected toggleCourseActive(course: TrainingCourse): void {
    const request$ = course.isActive ? this.courseService.deactivate(course.id) : this.courseService.activate(course.id);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(course.isActive ? 'training.courses.toast.deactivated' : 'training.courses.toast.activated'));
        this.loadCourses();
      },
      error: () => this.toastService.error(this.translate.instant('training.courses.toast.updateStatusFailed')),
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
        this.toastService.success(this.translate.instant('training.sessions.toast.created'));
        this.sessionForm.reset({ deliveryMode: 0 });
        this.creatingSession.set(false);
        this.loadSessions();
      },
      error: () => {
        this.toastService.error(this.translate.instant('training.sessions.toast.createFailed'));
        this.creatingSession.set(false);
      },
    });
  }

  protected completeSession(session: TrainingSession): void {
    this.sessionService.complete(session.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('training.sessions.toast.completed'));
        this.loadSessions();
      },
      error: () => this.toastService.error(this.translate.instant('training.sessions.toast.actionInvalid')),
    });
  }

  protected cancelSession(session: TrainingSession): void {
    this.sessionService.cancel(session.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('training.sessions.toast.cancelled'));
        this.loadSessions();
      },
      error: () => this.toastService.error(this.translate.instant('training.sessions.toast.actionInvalid')),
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
        this.toastService.success(this.translate.instant('training.sessions.toast.employeeEnrolled'));
        this.enrollForm.reset();
        this.enrolling.set(false);
        this.loadEnrollments();
        this.loadSessions();
      },
      error: () => {
        this.toastService.error(this.translate.instant('training.sessions.toast.enrollFailed'));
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
          this.toastService.success(this.translate.instant('training.sessions.toast.outcomeCompleted'));
          this.recordingOutcome.set(false);
          this.selectedEnrollment.set(null);
          this.loadEnrollments();
        },
        error: () => {
          this.toastService.error(this.translate.instant('training.sessions.toast.outcomeRecordFailed'));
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
        this.toastService.success(this.translate.instant('training.sessions.toast.outcomeFailed'));
        this.recordingOutcome.set(false);
        this.selectedEnrollment.set(null);
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error(this.translate.instant('training.sessions.toast.outcomeRecordFailed'));
        this.recordingOutcome.set(false);
      },
    });
  }

  protected markNoShow(enrollment: TrainingEnrollment): void {
    this.sessionService.markEnrollmentNoShow(enrollment.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('training.sessions.toast.noShow'));
        this.loadEnrollments();
      },
      error: () => this.toastService.error(this.translate.instant('training.sessions.toast.updateFailed')),
    });
  }

  protected cancelEnrollment(enrollment: TrainingEnrollment): void {
    this.sessionService.cancelEnrollment(enrollment.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('training.sessions.toast.enrollmentCancelled'));
        this.loadEnrollments();
        this.loadSessions();
      },
      error: () => this.toastService.error(this.translate.instant('training.sessions.toast.cancelEnrollmentFailed')),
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
