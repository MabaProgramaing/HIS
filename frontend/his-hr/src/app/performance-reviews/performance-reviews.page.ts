import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { PERFORMANCE_REVIEW_TYPES, PerformanceReview } from './performance-reviews.models';
import { PerformanceReviewService } from './performance-reviews.service';

@Component({
  selector: 'his-hr-performance-reviews-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Performance Reviews</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Review</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="performance-review-employee-id">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="performance-review-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="performance-review-cycle-id">
                Review Cycle <span aria-hidden="true">*</span>
                <p-select
                  inputId="performance-review-cycle-id"
                  formControlName="cycleId"
                  [options]="cycles()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select cycle..."
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="performance-review-reviewer-id">
                Reviewer <span aria-hidden="true">*</span>
                <p-select
                  inputId="performance-review-reviewer-id"
                  formControlName="reviewerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select reviewer..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="performance-review-review-type">
                Review Type
                <p-select
                  inputId="performance-review-review-type"
                  formControlName="reviewType"
                  [options]="reviewTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <gl-input type="date" label="Period Start" formControlName="periodStart" [required]="true" placeholder="YYYY-MM-DD" />
                <gl-input type="date" label="Period End" formControlName="periodEnd" [required]="true" placeholder="YYYY-MM-DD" />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Review</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Reviews</h2>

            <p-table [value]="reviews()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Cycle</th>
                  <th>Type</th>
                  <th>Period</th>
                  <th>Overall Score</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr (click)="open(r)" class="master-data-page__row">
                  <td>{{ r.employeeName }}</td>
                  <td>{{ r.cycleName }}</td>
                  <td>{{ r.reviewType }}</td>
                  <td>{{ r.periodStart }} – {{ r.periodEnd }}</td>
                  <td>{{ r.overallScore ?? '—' }}</td>
                  <td>{{ r.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">No performance reviews yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PerformanceReviewsPage {
  private readonly reviewService = inject(PerformanceReviewService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly reviewTypes = [...PERFORMANCE_REVIEW_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly reviews = signal<PerformanceReview[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    cycleId: [null as string | null, Validators.required],
    reviewerId: [null as string | null, Validators.required],
    reviewType: [0],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.cycleService.list(null, 1, 200).subscribe((page) => this.cycles.set([...page.items]));
    this.loadReviews();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.cycleId || !value.reviewerId) {
      return;
    }

    this.creating.set(true);

    this.reviewService
      .create(
        {
          employeeId: value.employeeId,
          cycleId: value.cycleId,
          reviewerId: value.reviewerId,
          reviewType: value.reviewType,
          periodStart: value.periodStart,
          periodEnd: value.periodEnd,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Performance review created.');
          this.creating.set(false);
          this.router.navigate(['/performance-reviews', id]);
        },
        error: () => {
          this.toastService.error('Failed to create performance review.');
          this.creating.set(false);
        },
      });
  }

  protected open(review: PerformanceReview): void {
    this.router.navigate(['/performance-reviews', review.id]);
  }

  private loadReviews(): void {
    this.reviewService.list(null, null, null).subscribe((page) => this.reviews.set([...page.items]));
  }
}
