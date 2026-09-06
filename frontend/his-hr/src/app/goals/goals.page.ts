import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { GOAL_LEVELS, GOAL_STATUSES, PerformanceGoal } from './goals.models';
import { GoalService } from './goals.service';

@Component({
  selector: 'his-hr-goals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'goals.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'goals.list.newGoalTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="goal-employee-id">
                {{ 'goals.list.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="goal-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'goals.list.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="goal-cycle-id">
                {{ 'goals.list.reviewCycle' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="goal-cycle-id"
                  formControlName="cycleId"
                  [options]="cycles()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'goals.list.selectCycle' | translate"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="goal-level">
                {{ 'goals.list.level' | translate }}
                <p-select
                  inputId="goal-level"
                  formControlName="level"
                  [options]="goalLevels()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input [label]="'goals.list.description' | translate" formControlName="description" [required]="true" />
              <div class="eval-page__row">
                <gl-input [label]="'goals.list.measurement' | translate" formControlName="measurement" [required]="true" />
                <gl-input [label]="'goals.list.target' | translate" formControlName="target" [required]="true" />
              </div>
              <div class="eval-page__row">
                <gl-input [label]="'goals.list.baseline' | translate" formControlName="baseline" [placeholder]="'goals.list.optionalPlaceholder' | translate" />
                <gl-input [label]="'goals.list.weight' | translate" type="number" formControlName="weight" [required]="true" />
              </div>
              <gl-input
                type="date"
                [label]="'goals.list.dueDate' | translate"
                formControlName="dueDate"
                [required]="true"
                [placeholder]="'goals.list.datePlaceholder' | translate"
              />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'goals.list.createGoal' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'goals.list.title' | translate }}</h2>

            <p-table [value]="goals()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'goals.list.employee' | translate }}</th>
                  <th>{{ 'goals.list.level' | translate }}</th>
                  <th>{{ 'goals.list.description' | translate }}</th>
                  <th>{{ 'goals.list.progress' | translate }}</th>
                  <th>{{ 'goals.list.due' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-g>
                <tr (click)="open(g)" class="master-data-page__row">
                  <td>{{ g.employeeName }}</td>
                  <td>{{ levelLabel(g.level) }}</td>
                  <td>{{ g.description }}</td>
                  <td>{{ g.progressPercent }}%</td>
                  <td>{{ g.dueDate }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(g.status)">{{ statusLabel(g.status) }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">{{ 'goals.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class GoalsPage {
  private readonly goalService = inject(GoalService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly goalLevels = computed(() => {
    this.translate.currentLang();
    return GOAL_LEVELS.map((l) => ({ value: l.value, label: this.translate.instant(`goals.levels.${l.translationKey}`) }));
  });
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly goals = signal<PerformanceGoal[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    cycleId: [null as string | null, Validators.required],
    level: [3],
    description: ['', Validators.required],
    measurement: ['', Validators.required],
    target: ['', Validators.required],
    baseline: [''],
    weight: [0, Validators.required],
    dueDate: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.cycleService.list(null, 1, 200).subscribe((page) => this.cycles.set([...page.items]));
    this.loadGoals();
  }

  protected levelLabel(levelName: string): string {
    const level = GOAL_LEVELS.find((l) => l.name === levelName);
    return level ? this.translate.instant(`goals.levels.${level.translationKey}`) : levelName;
  }

  protected statusLabel(statusName: string): string {
    const status = GOAL_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`goals.statuses.${status.translationKey}`) : statusName;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.cycleId) {
      return;
    }

    this.creating.set(true);

    this.goalService
      .create(
        {
          employeeId: value.employeeId,
          cycleId: value.cycleId,
          level: value.level,
          description: value.description,
          measurement: value.measurement,
          target: value.target,
          baseline: value.baseline || null,
          weight: value.weight,
          dueDate: value.dueDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('goals.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/goals', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('goals.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(goal: PerformanceGoal): void {
    this.router.navigate(['/goals', goal.id]);
  }

  private loadGoals(): void {
    this.goalService.list(null, null, null, null).subscribe((page) => this.goals.set([...page.items]));
  }
}
