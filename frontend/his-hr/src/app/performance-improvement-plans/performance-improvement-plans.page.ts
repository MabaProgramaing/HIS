import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PerformanceImprovementPlan } from './performance-improvement-plans.models';
import { PerformanceImprovementPlanService } from './performance-improvement-plans.service';

@Component({
  selector: 'his-hr-performance-improvement-plans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Performance Improvement Plans</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Improvement Plan</h2>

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
                Manager <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="managerId">
                  <option [ngValue]="null">Select manager...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                HR Representative (optional)
                <select class="master-data-page__select" formControlName="hrRepresentativeId">
                  <option [ngValue]="null">— (none)</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>

              <gl-input label="Issue" formControlName="issue" [required]="true" />
              <gl-input label="Expected Improvement" formControlName="expectedImprovement" [required]="true" />
              <gl-input label="Support Provided" formControlName="supportProvided" placeholder="optional" />

              <div class="eval-page__row">
                <gl-input type="date" label="Start Date" formControlName="startDate" [required]="true" placeholder="YYYY-MM-DD" />
                <gl-input type="date" label="End Date" formControlName="endDate" [required]="true" placeholder="YYYY-MM-DD" />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Plan</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Plans</h2>

            @if (plans().length === 0) {
              <p class="master-data-page__empty">No improvement plans yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Manager</th>
                      <th>Issue</th>
                      <th>Period</th>
                      <th>Outcome</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (p of plans(); track p.id) {
                      <tr (click)="open(p)" class="master-data-page__row">
                        <td>{{ p.employeeName }}</td>
                        <td>{{ p.managerName }}</td>
                        <td>{{ p.issue }}</td>
                        <td>{{ p.startDate }} – {{ p.endDate }}</td>
                        <td>{{ p.outcome }}</td>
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
export class PerformanceImprovementPlansPage {
  private readonly planService = inject(PerformanceImprovementPlanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly plans = signal<PerformanceImprovementPlan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    managerId: [null as string | null, Validators.required],
    hrRepresentativeId: [null as string | null],
    issue: ['', Validators.required],
    expectedImprovement: ['', Validators.required],
    supportProvided: [''],
    startDate: ['', Validators.required],
    endDate: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadPlans();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.managerId) {
      return;
    }

    this.creating.set(true);

    this.planService
      .create(
        {
          employeeId: value.employeeId,
          managerId: value.managerId,
          issue: value.issue,
          expectedImprovement: value.expectedImprovement,
          supportProvided: value.supportProvided || null,
          startDate: value.startDate,
          endDate: value.endDate,
          hrRepresentativeId: value.hrRepresentativeId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Improvement plan created.');
          this.creating.set(false);
          this.router.navigate(['/performance-improvement-plans', id]);
        },
        error: () => {
          this.toastService.error('Failed to create improvement plan.');
          this.creating.set(false);
        },
      });
  }

  protected open(plan: PerformanceImprovementPlan): void {
    this.router.navigate(['/performance-improvement-plans', plan.id]);
  }

  private loadPlans(): void {
    this.planService.list(null, null).subscribe((page) => this.plans.set([...page.items]));
  }
}
