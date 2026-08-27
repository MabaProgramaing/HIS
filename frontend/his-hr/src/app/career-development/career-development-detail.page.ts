import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { TrainingCourse } from '../training/training.models';
import { TrainingCourseService } from '../training/training.service';
import { CareerDevelopmentGapAnalysis, CareerDevelopmentPlan, DevelopmentActivity } from './career-development.models';
import { CareerDevelopmentService } from './career-development.service';

@Component({
  selector: 'his-hr-career-development-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (plan(); as p) {
        <div class="contract-form">
          <h1>{{ p.employeeName }} — {{ p.careerGoal }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ p.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (p.status === 'Active') {
                <gl-button [loading]="actionLoading()" (pressed)="achieve()">Achieve</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancel()">Cancel</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            @if (p.notes) { <p>Notes: {{ p.notes }}</p> }
            @if (p.targetPositionId) { <p>Target Position ID: {{ p.targetPositionId }}</p> }
          </section>

          @if (p.status === 'Active') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Add Activity</div>
              <form [formGroup]="activityForm" (ngSubmit)="addActivity(p)" class="master-data-page__form">
                <gl-input label="Description" formControlName="description" [required]="true" />
                <div class="contract-form__row">
                  <gl-input type="date" label="Target Date" formControlName="targetDate" [required]="true" placeholder="YYYY-MM-DD" />
                  <label class="master-data-page__field" for="career-training-course-id">
                    Training Course (optional)
                    <p-select
                      inputId="career-training-course-id"
                      formControlName="trainingCourseId"
                      [options]="courseOptions()"
                      optionLabel="label"
                      optionValue="value"
                      placeholder="— (none)"
                      [showClear]="true"
                      [filter]="true"
                      fluid
                    />
                  </label>
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingActivity()" [disabled]="activityForm.invalid" (pressed)="addActivity(p)">Add Activity</gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Activities</div>
            <p-table [value]="p.activities" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Description</th>
                  <th>Target Date</th>
                  <th>Status</th>
                  <th class="master-data-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-a>
                <tr>
                  <td>{{ a.description }}</td>
                  <td>{{ a.targetDate }}</td>
                  <td>{{ a.status }}</td>
                  <td class="master-data-page__actions-col">
                    @if (a.status === 'Planned') {
                      <gl-button variant="ghost" [loading]="workingActivityId() === a.id" (pressed)="startActivity(a)">Start</gl-button>
                    }
                    @if (a.status === 'InProgress') {
                      <gl-button variant="ghost" [loading]="workingActivityId() === a.id" (pressed)="completeActivity(a)">Complete</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="privilege-detail__empty">No activities yet.</td></tr>
              </ng-template>
            </p-table>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Gap Analysis</div>
            <div class="contract-form__row">
              <label class="master-data-page__field" for="career-gap-employee-id">
                Employee
                <p-select
                  inputId="career-gap-employee-id"
                  [(ngModel)]="gapEmployeeId"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="career-gap-position-id">
                Target Position
                <p-select
                  inputId="career-gap-position-id"
                  [(ngModel)]="gapPositionId"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select position..."
                  [filter]="true"
                  fluid
                />
              </label>
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="checkingGap()" [disabled]="!gapEmployeeId || !gapPositionId" (pressed)="checkGap()">Check Gap</gl-button>
            </div>

            @if (gapAnalysis(); as gap) {
              <p-table [value]="gap.competencies" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Competency</th>
                    <th>Mandatory</th>
                    <th>Employee Status</th>
                    <th>Gap</th>
                  </tr>
                </ng-template>
                <ng-template #body let-c>
                  <tr>
                    <td>{{ c.competencyName }}</td>
                    <td>{{ c.isMandatory ? 'Yes' : 'No' }}</td>
                    <td>{{ c.employeeStatus }}</td>
                    <td>{{ c.isGap ? 'Gap' : 'OK' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="4" class="privilege-detail__empty">No competency requirements found for that position.</td></tr>
                </ng-template>
              </p-table>

              @if (gap.competencies.length > 0) {
                <div class="master-data-page__form-actions">
                  <gl-button variant="secondary" [loading]="generatingRecommendations()" (pressed)="generateGapRecommendations()">
                    Generate AI Recommendations
                  </gl-button>
                </div>

                @if (gapRecommendations(); as recommendations) {
                  <p class="contract-form__ai-recommendations">{{ recommendations }}</p>
                }
              }
            }
          </section>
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

  private load(): void {
    this.planService.getById(this.planId).subscribe((plan) => this.plan.set(plan));
  }

  protected achieve(): void {
    this.actionLoading.set(true);

    this.planService.achieve(this.planId).subscribe({
      next: () => {
        this.toastService.success('Plan marked achieved.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.actionLoading.set(true);

    this.planService.cancel(this.planId).subscribe({
      next: () => {
        this.toastService.success('Plan cancelled.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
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
        this.toastService.success('Activity added.');
        this.addingActivity.set(false);
        this.activityForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add activity.');
        this.addingActivity.set(false);
      },
    });
  }

  protected startActivity(activity: DevelopmentActivity): void {
    this.workingActivityId.set(activity.id);

    this.planService.startActivity(activity.id).subscribe({
      next: () => {
        this.toastService.success('Activity started.');
        this.workingActivityId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to start activity.');
        this.workingActivityId.set(null);
      },
    });
  }

  protected completeActivity(activity: DevelopmentActivity): void {
    this.workingActivityId.set(activity.id);

    this.planService.completeActivity(activity.id).subscribe({
      next: () => {
        this.toastService.success('Activity completed.');
        this.workingActivityId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to complete activity.');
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
        this.toastService.error('Failed to run gap analysis.');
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
        this.toastService.error('Failed to generate AI recommendations.');
        this.generatingRecommendations.set(false);
      },
    });
  }
}
