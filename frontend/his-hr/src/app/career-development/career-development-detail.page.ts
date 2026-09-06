import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    InputComponent,
    SkeletonComponent,
    ReactiveFormsModule,
    FormsModule,
    SelectModule,
    TableModule,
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
              <form [formGroup]="activityForm" (ngSubmit)="addActivity(p)" class="master-data-page__form">
                <gl-input [label]="'careerDevelopment.detail.description' | translate" formControlName="description" [required]="true" />
                <div class="contract-form__row">
                  <gl-input
                    type="date"
                    [label]="'careerDevelopment.detail.targetDate' | translate"
                    formControlName="targetDate"
                    [required]="true"
                    [placeholder]="'careerDevelopment.detail.datePlaceholder' | translate"
                  />
                  <label class="master-data-page__field" for="career-training-course-id">
                    {{ 'careerDevelopment.detail.trainingCourseOptional' | translate }}
                    <p-select
                      inputId="career-training-course-id"
                      formControlName="trainingCourseId"
                      [options]="courseOptions()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'careerDevelopment.detail.noneOption' | translate"
                      [showClear]="true"
                      [filter]="true"
                      fluid
                    />
                  </label>
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingActivity()" [disabled]="activityForm.invalid" (pressed)="addActivity(p)">
                    {{ 'careerDevelopment.detail.addActivity' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'careerDevelopment.detail.activities' | translate }}</div>
            <p-table [value]="p.activities" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'careerDevelopment.detail.description' | translate }}</th>
                  <th>{{ 'careerDevelopment.detail.targetDate' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-a>
                <tr>
                  <td>{{ a.description }}</td>
                  <td>{{ a.targetDate }}</td>
                  <td><span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(a.status)">{{ activityStatusLabel(a.status) }}</span></td>
                  <td class="master-data-page__actions-col">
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
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="privilege-detail__empty">{{ 'careerDevelopment.detail.noActivities' | translate }}</td></tr>
              </ng-template>
            </p-table>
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
              <p-table [value]="gap.competencies" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'careerDevelopment.detail.competency' | translate }}</th>
                    <th>{{ 'careerDevelopment.detail.mandatory' | translate }}</th>
                    <th>{{ 'careerDevelopment.detail.employeeStatus' | translate }}</th>
                    <th>{{ 'competencies.fields.requiredLevel' | translate }}</th>
                    <th>{{ 'competencies.fields.achievedLevel' | translate }}</th>
                    <th>{{ 'careerDevelopment.detail.gap' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-c>
                  <tr>
                    <td>{{ c.competencyName }}</td>
                    <td>{{ (c.isMandatory ? 'careerDevelopment.detail.yes' : 'careerDevelopment.detail.no') | translate }}</td>
                    <td><span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(c.employeeStatus)">{{ competencyStatusLabel(c.employeeStatus) }}</span></td>
                    <td>{{ competencyLevelLabel(c.requiredLevel) }}</td>
                    <td>{{ c.achievedLevel ? competencyLevelLabel(c.achievedLevel) : '—' }}</td>
                    <td>{{ (c.isGap ? 'careerDevelopment.detail.gap' : 'careerDevelopment.detail.ok') | translate }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="privilege-detail__empty">{{ 'careerDevelopment.detail.noCompetencyRequirements' | translate }}</td></tr>
                </ng-template>
              </p-table>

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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly plan = signal<CareerDevelopmentPlan | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((x) => ({ label: `${x.code} — ${x.jobName}`, value: x.id })));
  protected readonly courses = signal<TrainingCourse[]>([]);
  protected readonly courseOptions = computed(() => this.courses().map((x) => ({ label: `${x.code} — ${x.name}`, value: x.id })));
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

  protected gapEmployeeId: string | null = null;
  protected gapPositionId: string | null = null;

  protected readonly activityForm = this.formBuilder.nonNullable.group({
    description: ['', Validators.required],
    targetDate: ['', Validators.required],
    trainingCourseId: [null as string | null],
  });

  private planId!: string;

  constructor() {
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
