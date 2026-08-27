import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { GOAL_LEVELS, PerformanceGoal } from './goals.models';
import { GoalService } from './goals.service';

@Component({
  selector: 'his-hr-goals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Goals</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Goal</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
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
                Review Cycle <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="cycleId">
                  <option [ngValue]="null">Select cycle...</option>
                  @for (c of cycles(); track c.id) {
                    <option [ngValue]="c.id">{{ c.name }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Level
                <select class="master-data-page__select" formControlName="level">
                  @for (l of goalLevels; track l.value) {
                    <option [ngValue]="l.value">{{ l.label }}</option>
                  }
                </select>
              </label>

              <gl-input label="Description" formControlName="description" [required]="true" />
              <div class="eval-page__row">
                <gl-input label="Measurement" formControlName="measurement" [required]="true" />
                <gl-input label="Target" formControlName="target" [required]="true" />
              </div>
              <div class="eval-page__row">
                <gl-input label="Baseline" formControlName="baseline" placeholder="optional" />
                <gl-input label="Weight" type="number" formControlName="weight" [required]="true" />
              </div>
              <gl-input type="date" label="Due Date" formControlName="dueDate" [required]="true" placeholder="YYYY-MM-DD" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Goal</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Goals</h2>

            @if (goals().length === 0) {
              <p class="master-data-page__empty">No goals yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Level</th>
                      <th>Description</th>
                      <th>Progress</th>
                      <th>Due</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (g of goals(); track g.id) {
                      <tr (click)="open(g)" class="master-data-page__row">
                        <td>{{ g.employeeName }}</td>
                        <td>{{ g.level }}</td>
                        <td>{{ g.description }}</td>
                        <td>{{ g.progressPercent }}%</td>
                        <td>{{ g.dueDate }}</td>
                        <td>{{ g.status }}</td>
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
export class GoalsPage {
  private readonly goalService = inject(GoalService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly goalLevels = GOAL_LEVELS;
  protected readonly employees = signal<Employee[]>([]);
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
          this.toastService.success('Goal created.');
          this.creating.set(false);
          this.router.navigate(['/goals', id]);
        },
        error: () => {
          this.toastService.error('Failed to create goal.');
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
