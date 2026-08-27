import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PROBATION_OUTCOMES, PROBATION_REVIEW_TYPES, ProbationRecordDetail } from './probation.models';
import { ProbationService } from './probation.service';

@Component({
  selector: 'his-hr-probation-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (record(); as record) {
        <div class="probation-detail">
          <h1>{{ record.employeeName }}'s Probation</h1>

          <div class="probation-detail__status-bar">
            <span>Start: {{ record.startDate }}</span>
            <span>Period: {{ record.periodMonths }} months</span>
            <span>Current End: <strong>{{ record.currentEndDate }}</strong></span>
            <span>Status: <strong>{{ record.status }}</strong></span>
          </div>

          <section class="probation-detail__card">
            <h2 class="probation-detail__card-title">Review History</h2>

            @if (record.reviews.length === 0) {
              <p class="probation-detail__empty">No reviews recorded yet.</p>
            } @else {
              <div class="probation-detail__reviews">
                @for (review of record.reviews; track review.id) {
                  <div class="probation-detail__review">
                    <div class="probation-detail__review-header">
                      <strong>{{ review.reviewType }}</strong>
                      <span>{{ review.reviewDate }}</span>
                      @if (review.outcome) {
                        <span class="probation-detail__outcome-badge">{{ review.outcome }}</span>
                      }
                    </div>
                    <div class="probation-detail__review-meta">
                      Reviewer: {{ review.reviewerName }}
                      @if (review.rating) {
                        · Rating: {{ review.rating }}/5
                      }
                    </div>
                    @if (review.notes) {
                      <p class="probation-detail__review-notes">{{ review.notes }}</p>
                    }
                  </div>
                }
              </div>
            }
          </section>

          @if (isOpen(record.status)) {
            <section class="probation-detail__card">
              <h2 class="probation-detail__card-title">Record a Review</h2>

              <form [formGroup]="reviewForm" (ngSubmit)="submitReview()" class="probation-detail__form">
                <div class="probation-detail__row">
                  <label class="probation-detail__field" for="probation-review-type">
                    Review Type <span class="probation-detail__required" aria-hidden="true">*</span>
                    <p-select
                      inputId="probation-review-type"
                      formControlName="reviewType"
                      [options]="reviewTypes"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <gl-input label="Review Date" type="date" placeholder="YYYY-MM-DD" formControlName="reviewDate" [required]="true" />
                </div>

                <div class="probation-detail__row">
                  <label class="probation-detail__field" for="probation-reviewer">
                    Reviewer <span class="probation-detail__required" aria-hidden="true">*</span>
                    <p-select
                      inputId="probation-reviewer"
                      formControlName="reviewerId"
                      [options]="employees()"
                      optionLabel="fullName"
                      optionValue="id"
                      placeholder="Select reviewer..."
                      [filter]="true"
                      fluid
                    />
                  </label>
                  <gl-input label="Rating (1-5)" type="number" formControlName="rating" />
                </div>

                <gl-input label="Notes" formControlName="notes" />

                <label class="probation-detail__field" for="probation-outcome">
                  Decision (optional — leave blank for a progress-only checkpoint)
                  <p-select
                    inputId="probation-outcome"
                    formControlName="outcome"
                    [options]="outcomes"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="— (no decision yet)"
                    [showClear]="true"
                    fluid
                  />
                </label>

                @if (reviewForm.controls.outcome.value === 1) {
                  <gl-input label="New End Date" type="date" placeholder="YYYY-MM-DD" formControlName="newEndDate" [required]="true" />
                }

                <div class="probation-detail__form-actions">
                  <gl-button [loading]="submitting()" [disabled]="reviewForm.invalid" (pressed)="submitReview()">Submit</gl-button>
                </div>
              </form>
            </section>
          }
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './probation-detail.page.scss',
})
export class ProbationDetailPage {
  private readonly probationService = inject(ProbationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly reviewTypes = [...PROBATION_REVIEW_TYPES];
  protected readonly outcomes = [...PROBATION_OUTCOMES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly record = signal<ProbationRecordDetail | null>(null);
  protected readonly submitting = signal(false);

  private recordId: string;

  protected readonly reviewForm = this.formBuilder.nonNullable.group({
    reviewType: [0, Validators.required],
    reviewDate: ['', Validators.required],
    reviewerId: [null as string | null, Validators.required],
    rating: [null as number | null],
    notes: [null as string | null],
    outcome: [null as number | null],
    newEndDate: [null as string | null],
  });

  constructor() {
    this.recordId = this.route.snapshot.paramMap.get('id') as string;
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected isOpen(status: string): boolean {
    return status === 'InProgress' || status === 'Extended' || status === 'ImprovementPlan';
  }

  private load(): void {
    this.probationService.getById(this.recordId).subscribe((record) => this.record.set(record));
  }

  protected submitReview(): void {
    if (this.reviewForm.invalid) {
      return;
    }

    const value = this.reviewForm.getRawValue();

    if (!value.reviewerId) {
      return;
    }

    this.submitting.set(true);

    this.probationService
      .recordReview(
        this.recordId,
        {
          reviewType: value.reviewType,
          reviewDate: value.reviewDate,
          reviewerId: value.reviewerId,
          rating: value.rating,
          notes: value.notes,
          outcome: value.outcome,
          newEndDate: value.newEndDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Review recorded.');
          this.submitting.set(false);
          this.reviewForm.reset({ reviewType: 0 });
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record review.');
          this.submitting.set(false);
        },
      });
  }
}
