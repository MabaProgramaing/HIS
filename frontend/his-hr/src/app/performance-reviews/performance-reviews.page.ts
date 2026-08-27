import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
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
                Reviewer <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="reviewerId">
                  <option [ngValue]="null">Select reviewer...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Review Type
                <select class="master-data-page__select" formControlName="reviewType">
                  @for (t of reviewTypes; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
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

            @if (reviews().length === 0) {
              <p class="master-data-page__empty">No performance reviews yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Cycle</th>
                      <th>Type</th>
                      <th>Period</th>
                      <th>Overall Score</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (r of reviews(); track r.id) {
                      <tr (click)="open(r)" class="master-data-page__row">
                        <td>{{ r.employeeName }}</td>
                        <td>{{ r.cycleName }}</td>
                        <td>{{ r.reviewType }}</td>
                        <td>{{ r.periodStart }} – {{ r.periodEnd }}</td>
                        <td>{{ r.overallScore ?? '—' }}</td>
                        <td>{{ r.status }}</td>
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
export class PerformanceReviewsPage {
  private readonly reviewService = inject(PerformanceReviewService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly reviewTypes = PERFORMANCE_REVIEW_TYPES;
  protected readonly employees = signal<Employee[]>([]);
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
