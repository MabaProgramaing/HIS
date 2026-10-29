import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { GOAL_LEVELS, GOAL_STATUSES, GoalProgressUpdate, PerformanceGoal } from './goals.models';
import { GoalService } from './goals.service';

@Component({
  selector: 'his-hr-goal-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SkeletonComponent,
    DynamicFormComponent,
    FormsModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (goal(); as g) {
        <div class="contract-form">
          <h1>{{ g.employeeName }} — {{ g.description }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(g.status)">{{ statusLabel() }}</span>
              &middot;
              {{ 'goals.detail.progress' | translate }}: <strong>{{ g.progressPercent }}%</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (g.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="activate()">{{ 'common.activate' | translate }}</gl-button>
              }
              @if (g.status === 'Active') {
                <gl-button [loading]="actionLoading()" (pressed)="complete()">{{ 'goals.detail.complete' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (g.status === 'Active') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'goals.detail.recordProgress' | translate }}</div>
              <form (ngSubmit)="recordProgress()" class="master-data-page__form">
                <pf-dynamic-form [definition]="progressDefinition()" [form]="progressForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="recordingProgress()" [disabled]="!progressFormState.valid()" (pressed)="recordProgress()">
                    {{ 'goals.detail.recordProgress' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'goals.detail.ratings' | translate }}</div>
            <div class="contract-form__row">
              <gl-input
                [label]="'goals.detail.managerRating' | translate"
                type="number"
                [(ngModel)]="managerRatingInput"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-button [loading]="savingManagerRating()" (pressed)="saveManagerRating()">{{ 'goals.detail.saveManagerRating' | translate }}</gl-button>
            </div>
            <div class="contract-form__row">
              <gl-input
                [label]="'goals.detail.employeeRating' | translate"
                type="number"
                [(ngModel)]="employeeRatingInput"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-button [loading]="savingEmployeeRating()" (pressed)="saveEmployeeRating()">{{ 'goals.detail.saveEmployeeRating' | translate }}</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'goals.detail.details' | translate }}</div>
            <p>{{ 'goals.detail.level' | translate }}: {{ levelLabel() }} &middot; {{ 'goals.detail.weight' | translate }}: {{ g.weight }}</p>
            <p>
              {{ 'goals.detail.measurement' | translate }}: {{ g.measurement }} &middot; {{ 'goals.detail.target' | translate }}: {{ g.target }}
              @if (g.baseline) { &middot; {{ 'goals.detail.baseline' | translate }}: {{ g.baseline }} }
            </p>
            <p>{{ 'goals.detail.due' | translate }}: {{ g.dueDate }}</p>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'goals.detail.progressHistory' | translate }}</div>
            @if (progressUpdates().length === 0) {
              <p class="privilege-detail__empty">{{ 'goals.detail.noProgressUpdates' | translate }}</p>
            } @else {
              <div class="privilege-detail__list">
                @for (p of progressUpdates(); track p.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ p.progressPercent }}%</strong> {{ 'goals.detail.by' | translate }} {{ p.updatedByName }} ({{ p.recordedAt.substring(0, 10) }})
                      @if (p.evidence) { — {{ p.evidence }} }
                    </span>
                  </div>
                }
              </div>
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
export class GoalDetailPage {
  private readonly goalService = inject(GoalService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly goal = signal<PerformanceGoal | null>(null);
  protected readonly progressUpdates = signal<GoalProgressUpdate[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly actionLoading = signal(false);
  protected readonly recordingProgress = signal(false);
  protected readonly savingManagerRating = signal(false);
  protected readonly savingEmployeeRating = signal(false);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusLabel = computed(() => {
    this.translate.currentLang();
    const status = GOAL_STATUSES.find((s) => s.name === this.goal()?.status);
    return status ? this.translate.instant(`goals.statuses.${status.translationKey}`) : (this.goal()?.status ?? '');
  });

  protected readonly levelLabel = computed(() => {
    this.translate.currentLang();
    const level = GOAL_LEVELS.find((l) => l.name === this.goal()?.level);
    return level ? this.translate.instant(`goals.levels.${level.translationKey}`) : (this.goal()?.level ?? '');
  });

  protected managerRatingInput: number | null = null;
  protected employeeRatingInput: number | null = null;

  private static readonly PROGRESS_FIELDS: readonly FieldDefinition[] = [
    { key: 'progressPercent', fieldType: 'number', required: true },
    { key: 'evidence', fieldType: 'textarea' },
    { key: 'updatedById', fieldType: 'select', required: true },
  ];

  protected readonly progressForm = buildFormGroup({ id: 'goal-progress', fields: GoalDetailPage.PROGRESS_FIELDS }, { progressPercent: 0 });
  protected readonly progressFormState = trackFormInstanceState(this.progressForm);

  protected readonly progressDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'goal-progress',
      fields: [
        { ...GoalDetailPage.PROGRESS_FIELDS[0], label: this.translate.instant('goals.detail.progressPercent') },
        { ...GoalDetailPage.PROGRESS_FIELDS[1], label: this.translate.instant('goals.detail.evidence'), props: { placeholder: this.translate.instant('goals.detail.optionalPlaceholder') } },
        { ...GoalDetailPage.PROGRESS_FIELDS[2], label: this.translate.instant('goals.detail.updatedBy'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('goals.detail.selectEmployee') } },
      ],
    };
  });

  private goalId!: string;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.goalId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.goalService.getById(this.goalId).subscribe((goal) => {
      this.goal.set(goal);
      this.managerRatingInput = goal.managerRating;
      this.employeeRatingInput = goal.employeeRating;
    });
    this.goalService.listProgress(this.goalId).subscribe((updates) => this.progressUpdates.set([...updates]));
  }

  protected activate(): void {
    this.runLifecycleAction(this.goalService.activate(this.goalId), this.translate.instant('goals.toast.activated'));
  }

  protected complete(): void {
    this.runLifecycleAction(this.goalService.complete(this.goalId), this.translate.instant('goals.toast.completed'));
  }

  protected cancel(): void {
    this.runLifecycleAction(this.goalService.cancel(this.goalId), this.translate.instant('goals.toast.cancelled'));
  }

  protected recordProgress(): void {
    if (this.progressForm.invalid) {
      return;
    }

    const value = this.progressForm.getRawValue();

    if (!value.updatedById) {
      return;
    }

    this.recordingProgress.set(true);

    this.goalService.recordProgress(this.goalId, { progressPercent: value.progressPercent, evidence: value.evidence || null, updatedById: value.updatedById }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('goals.toast.progressRecorded'));
        this.recordingProgress.set(false);
        this.progressForm.reset({ progressPercent: 0, updatedById: value.updatedById });
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('goals.toast.progressFailed'));
        this.recordingProgress.set(false);
      },
    });
  }

  protected saveManagerRating(): void {
    if (this.managerRatingInput === null) {
      return;
    }

    this.savingManagerRating.set(true);

    this.goalService.setManagerRating(this.goalId, this.managerRatingInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('goals.toast.managerRatingSaved'));
        this.savingManagerRating.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('goals.toast.managerRatingFailed'));
        this.savingManagerRating.set(false);
      },
    });
  }

  protected saveEmployeeRating(): void {
    if (this.employeeRatingInput === null) {
      return;
    }

    this.savingEmployeeRating.set(true);

    this.goalService.setEmployeeRating(this.goalId, this.employeeRatingInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('goals.toast.employeeRatingSaved'));
        this.savingEmployeeRating.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('goals.toast.employeeRatingFailed'));
        this.savingEmployeeRating.set(false);
      },
    });
  }

  private runLifecycleAction(request$: Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('goals.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
