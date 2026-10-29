import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, SkeletonComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { COMPETENCY_LEVELS } from '../competencies/competency.models';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { TrainingCourse } from '../training/training.models';
import { TrainingCourseService } from '../training/training.service';
import {
  CAREER_DEVELOPMENT_PLAN_STATUSES,
  CareerDevelopmentGapAnalysis,
  CareerDevelopmentPlan,
  COMPETENCY_ASSESSMENT_STATUSES,
  CompetencyGap,
  DEVELOPMENT_ACTIVITY_STATUSES,
  DevelopmentActivity,
} from './career-development.models';
import { CareerDevelopmentService } from './career-development.service';

@Component({
  selector: 'his-hr-career-development-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableCellDirective,
    DataTableComponent,
    SkeletonComponent,
    DynamicFormComponent,
    FormsModule,
    SelectModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (plan(); as p) {
        <div class="contract-form">
          <h1>{{ p.employeeName }} — {{ p.careerGoal }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(p.status)">{{ statusLabel() }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (p.status === 'Active') {
                <gl-button [loading]="actionLoading()" (pressed)="achieve()">{{ 'careerDevelopment.detail.achieve' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'careerDevelopment.detail.details' | translate }}</div>
            @if (p.notes) { <p>{{ 'careerDevelopment.detail.notes' | translate }}: {{ p.notes }}</p> }
            @if (p.targetPositionId) { <p>{{ 'careerDevelopment.detail.targetPositionId' | translate }}: {{ p.targetPositionId }}</p> }
          </section>

          @if (p.status === 'Active') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'careerDevelopment.detail.addActivity' | translate }}</div>
              <form (ngSubmit)="addActivity(p)" class="master-data-page__form">
                <pf-dynamic-form [definition]="activityDefinition()" [form]="activityForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingActivity()" [disabled]="!activityFormState.valid()" (pressed)="addActivity(p)">
                    {{ 'careerDevelopment.detail.addActivity' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <gl-data-table
              [items]="p.activities"
              [columns]="activityColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'careerDevelopment.detail.activities' | translate"
            >
              <ng-template glCell="status" let-a>
                <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(a.status)">{{ activityStatusLabel(a.status) }}</span>
              </ng-template>
              <ng-template glCell="actions" let-a>
                @if (a.status === 'Planned') {
                  <gl-button variant="ghost" [loading]="workingActivityId() === a.id" (pressed)="startActivity(a)">
                    {{ 'careerDevelopment.detail.start' | translate }}
                  </gl-button>
                }
                @if (a.status === 'InProgress') {
                  <gl-button variant="ghost" [loading]="workingActivityId() === a.id" (pressed)="completeActivity(a)">
                    {{ 'careerDevelopment.detail.complete' | translate }}
                  </gl-button>
                }
              </ng-template>
            </gl-data-table>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'careerDevelopment.detail.gapAnalysis' | translate }}</div>
            <div class="contract-form__row">
              <label class="master-data-page__field" for="career-gap-employee-id">
                {{ 'careerDevelopment.detail.employee' | translate }}
                <p-select
                  inputId="career-gap-employee-id"
                  [(ngModel)]="gapEmployeeId"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'careerDevelopment.detail.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="career-gap-position-id">
                {{ 'careerDevelopment.detail.targetPosition' | translate }}
                <p-select
                  inputId="career-gap-position-id"
                  [(ngModel)]="gapPositionId"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'careerDevelopment.detail.selectPosition' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="checkingGap()" [disabled]="!gapEmployeeId || !gapPositionId" (pressed)="checkGap()">
                {{ 'careerDevelopment.detail.checkGap' | translate }}
              </gl-button>
            </div>

            @if (gapAnalysis(); as gap) {
              <gl-data-table [items]="gap.competencies" [columns]="gapColumns()" [lazy]="false" [rowKey]="'competencyId'">
                <ng-template glCell="employeeStatus" let-c>
                  <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(c.employeeStatus)">{{ competencyStatusLabel(c.employeeStatus) }}</span>
                </ng-template>
              </gl-data-table>

              @if (gap.competencies.length > 0) {
                <div class="master-data-page__form-actions">
                  <gl-button variant="secondary" [loading]="generatingRecommendations()" (pressed)="generateGapRecommendations()">
                    {{ 'careerDevelopment.detail.generateRecommendations' | translate }}
                  </gl-button>
                </div>

                @if (gapRecommendations(); as recommendations) {
                  <p class="contract-form__ai-recommendations">{{ recommendations }}</p>
                }
              }
            }
          </section>
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class CareerDevelopmentDetailPage {
  private readonly planService = inject(CareerDevelopmentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly courseService = inject(TrainingCourseService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly plan = signal<CareerDevelopmentPlan | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((x) => ({ label: `${x.code} — ${x.jobName}`, value: x.id })));
  protected readonly courses = signal<TrainingCourse[]>([]);
  protected readonly courseOptions = computed(() => this.courses().map((x) => ({ label: `${x.code} — ${x.name}`, value: x.id })));
  protected readonly courseFieldOptions = computed<readonly FieldOption[]>(() => this.courses().map((x) => ({ id: x.id, label: `${x.code} — ${x.name}` })));
  protected readonly actionLoading = signal(false);
  protected readonly addingActivity = signal(false);
  protected readonly workingActivityId = signal<string | null>(null);
  protected readonly checkingGap = signal(false);
  protected readonly gapAnalysis = signal<CareerDevelopmentGapAnalysis | null>(null);
  protected readonly generatingRecommendations = signal(false);
  protected readonly gapRecommendations = signal<string | null>(null);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusLabel = computed(() => {
    this.translate.currentLang();
    const status = CAREER_DEVELOPMENT_PLAN_STATUSES.find((s) => s.name === this.plan()?.status);
    return status ? this.translate.instant(`careerDevelopment.statuses.${status.translationKey}`) : (this.plan()?.status ?? '');
  });

  protected readonly activityColumns = computed<DataTableColumn<DevelopmentActivity>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'description', header: this.translate.instant('careerDevelopment.detail.description'), alwaysVisible: true, cell: (row) => row.description },
      { key: 'targetDate', header: this.translate.instant('careerDevelopment.detail.targetDate'), cell: (row) => row.targetDate },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'actions', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

  protected readonly gapColumns = computed<DataTableColumn<CompetencyGap>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'competencyName', header: this.translate.instant('careerDevelopment.detail.competency'), alwaysVisible: true, cell: (row) => row.competencyName },
      { key: 'isMandatory', header: this.translate.instant('careerDevelopment.detail.mandatory'), cell: (row) => this.translate.instant(row.isMandatory ? 'careerDevelopment.detail.yes' : 'careerDevelopment.detail.no') },
      { key: 'employeeStatus', header: this.translate.instant('careerDevelopment.detail.employeeStatus'), exportable: false },
      { key: 'requiredLevel', header: this.translate.instant('competencies.fields.requiredLevel'), cell: (row) => this.competencyLevelLabel(row.requiredLevel) },
      { key: 'achievedLevel', header: this.translate.instant('competencies.fields.achievedLevel'), cell: (row) => (row.achievedLevel ? this.competencyLevelLabel(row.achievedLevel) : '—') },
      { key: 'isGap', header: this.translate.instant('careerDevelopment.detail.gap'), cell: (row) => this.translate.instant(row.isGap ? 'careerDevelopment.detail.gap' : 'careerDevelopment.detail.ok') },
    ];
  });

  protected gapEmployeeId: string | null = null;
  protected gapPositionId: string | null = null;

  private static readonly ACTIVITY_FIELDS: readonly FieldDefinition[] = [
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'targetDate', fieldType: 'date', required: true },
    { key: 'trainingCourseId', fieldType: 'select' },
  ];

  protected readonly activityForm = buildFormGroup({ id: 'career-development-activity', fields: CareerDevelopmentDetailPage.ACTIVITY_FIELDS });
  protected readonly activityFormState = trackFormInstanceState(this.activityForm);

  protected readonly activityDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'career-development-activity',
      fields: [
        { ...CareerDevelopmentDetailPage.ACTIVITY_FIELDS[0], label: this.translate.instant('careerDevelopment.detail.description') },
        { ...CareerDevelopmentDetailPage.ACTIVITY_FIELDS[1], label: this.translate.instant('careerDevelopment.detail.targetDate'), props: { placeholder: this.translate.instant('careerDevelopment.detail.datePlaceholder') } },
        { ...CareerDevelopmentDetailPage.ACTIVITY_FIELDS[2], label: this.translate.instant('careerDevelopment.detail.trainingCourseOptional'), props: { options: this.courseFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('careerDevelopment.detail.noneOption') } },
      ],
    };
  });

  private planId!: string;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.courseService.list(null, null, true, 1, 200).subscribe((page) => this.courses.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.planId = id;
        this.load();
      }
    });
  }

  protected activityStatusLabel(statusName: string): string {
    const status = DEVELOPMENT_ACTIVITY_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`careerDevelopment.activityStatuses.${status.translationKey}`) : statusName;
  }

  protected competencyStatusLabel(statusName: string): string {
    const status = COMPETENCY_ASSESSMENT_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`careerDevelopment.competencyStatuses.${status.translationKey}`) : statusName;
  }

  protected competencyLevelLabel(levelName: string): string {
    const level = COMPETENCY_LEVELS.find((l) => l.name === levelName);
    return level ? this.translate.instant(`competencies.levels.${level.translationKey}`) : levelName;
  }

  private load(): void {
    this.planService.getById(this.planId).subscribe((plan) => this.plan.set(plan));
  }

  protected achieve(): void {
    this.actionLoading.set(true);

    this.planService.achieve(this.planId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('careerDevelopment.toast.achieved'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.actionLoading.set(true);

    this.planService.cancel(this.planId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('careerDevelopment.toast.cancelled'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected addActivity(plan: CareerDevelopmentPlan): void {
    if (this.activityForm.invalid) {
      return;
    }

    const value = this.activityForm.getRawValue();
    this.addingActivity.set(true);

    this.planService.addActivity(plan.id, value.description, value.targetDate, value.trainingCourseId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('careerDevelopment.toast.activityAdded'));
        this.addingActivity.set(false);
        this.activityForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.activityAddFailed'));
        this.addingActivity.set(false);
      },
    });
  }

  protected startActivity(activity: DevelopmentActivity): void {
    this.workingActivityId.set(activity.id);

    this.planService.startActivity(activity.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('careerDevelopment.toast.activityStarted'));
        this.workingActivityId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.activityStartFailed'));
        this.workingActivityId.set(null);
      },
    });
  }

  protected completeActivity(activity: DevelopmentActivity): void {
    this.workingActivityId.set(activity.id);

    this.planService.completeActivity(activity.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('careerDevelopment.toast.activityCompleted'));
        this.workingActivityId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.activityCompleteFailed'));
        this.workingActivityId.set(null);
      },
    });
  }

  protected checkGap(): void {
    if (!this.gapEmployeeId || !this.gapPositionId) {
      return;
    }

    this.checkingGap.set(true);

    this.planService.gapAnalysis(this.gapEmployeeId, this.gapPositionId).subscribe({
      next: (gap) => {
        this.gapAnalysis.set(gap);
        this.gapRecommendations.set(null);
        this.checkingGap.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.gapAnalysisFailed'));
        this.checkingGap.set(false);
      },
    });
  }

  protected generateGapRecommendations(): void {
    if (!this.gapEmployeeId || !this.gapPositionId) {
      return;
    }

    this.generatingRecommendations.set(true);

    this.planService.gapRecommendations(this.gapEmployeeId, this.gapPositionId).subscribe({
      next: (result) => {
        this.gapRecommendations.set(result.summary);
        this.generatingRecommendations.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('careerDevelopment.toast.recommendationsFailed'));
        this.generatingRecommendations.set(false);
      },
    });
  }
}
