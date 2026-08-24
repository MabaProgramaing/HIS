import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { CareerDevelopmentPlan } from './career-development.models';
import { CareerDevelopmentService } from './career-development.service';

@Component({
  selector: 'his-hr-career-development-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Career Development</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Development Plan</h2>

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

              <gl-input label="Career Goal" formControlName="careerGoal" [required]="true" />

              <label class="master-data-page__field">
                Target Position (optional)
                <select class="master-data-page__select" formControlName="targetPositionId">
                  <option [ngValue]="null">— (none)</option>
                  @for (p of positions(); track p.id) {
                    <option [ngValue]="p.id">{{ p.code }} — {{ p.jobName }}</option>
                  }
                </select>
              </label>

              <gl-input label="Notes" formControlName="notes" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Plan</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Plans</h2>

            @if (plans().length === 0) {
              <p class="master-data-page__empty">No development plans yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Career Goal</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (p of plans(); track p.id) {
                      <tr (click)="open(p)" class="master-data-page__row">
                        <td>{{ p.employeeName }}</td>
                        <td>{{ p.careerGoal }}</td>
                        <td>{{ p.status }}</td>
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
export class CareerDevelopmentPage {
  private readonly planService = inject(CareerDevelopmentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly plans = signal<CareerDevelopmentPlan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    careerGoal: ['', Validators.required],
    targetPositionId: [null as string | null],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.loadPlans();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.planService
      .create(
        { employeeId: value.employeeId, careerGoal: value.careerGoal, targetPositionId: value.targetPositionId, notes: value.notes || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Development plan created.');
          this.creating.set(false);
          this.router.navigate(['/career-development', id]);
        },
        error: () => {
          this.toastService.error('Failed to create development plan.');
          this.creating.set(false);
        },
      });
  }

  protected open(plan: CareerDevelopmentPlan): void {
    this.router.navigate(['/career-development', plan.id]);
  }

  private loadPlans(): void {
    this.planService.list(null, null).subscribe((page) => this.plans.set([...page.items]));
  }
}
