import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PROBATION_OUTCOMES, PROBATION_REVIEW_TYPES, ProbationRecordDetail } from './probation.models';
import { ProbationService } from './probation.service';

@Component({
  selector: 'his-hr-probation-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (record(); as record) {
        <div class="probation-detail">
          <h1>{{ translate.instant('probation.detail.title', { name: record.employeeName }) }}</h1>

          <div class="probation-detail__status-bar">
            <span>{{ 'probation.detail.start' | translate }}: {{ record.startDate }}</span>
            <span>{{ translate.instant('probation.detail.period', { months: record.periodMonths }) }}</span>
            <span>{{ 'probation.detail.currentEnd' | translate }}: <strong>{{ record.currentEndDate }}</strong></span>
            <span>{{ 'common.status' | translate }}: <strong>{{ ('probation.statuses.' + statusKey(record.status)) | translate }}</strong></span>
          </div>

          <section class="probation-detail__card">
            <h2 class="probation-detail__card-title">{{ 'probation.detail.reviewHistory' | translate }}</h2>

            @if (record.reviews.length === 0) {
              <p class="probation-detail__empty">{{ 'probation.detail.noReviews' | translate }}</p>
            } @else {
              <div class="probation-detail__reviews">
                @for (review of record.reviews; track review.id) {
                  <div class="probation-detail__review">
                    <div class="probation-detail__review-header">
                      <strong>{{ ('probation.reviewTypes.' + statusKey(review.reviewType)) | translate }}</strong>
                      <span>{{ review.reviewDate }}</span>
                      @if (review.outcome) {
                        <span class="probation-detail__outcome-badge">{{ ('probation.outcomes.' + statusKey(review.outcome)) | translate }}</span>
                      }
                    </div>
                    <div class="probation-detail__review-meta">
                      {{ 'probation.detail.reviewer' | translate }}: {{ review.reviewerName }}
                      @if (review.rating) {
                        · {{ translate.instant('probation.detail.ratingValue', { rating: review.rating }) }}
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
              <h2 class="probation-detail__card-title">{{ 'probation.detail.recordReview' | translate }}</h2>

              <form [formGroup]="reviewForm" (ngSubmit)="submitReview()" class="probation-detail__form">
                <div class="probation-detail__row">
                  <label class="probation-detail__field" for="probation-review-type">
                    {{ 'probation.detail.reviewType' | translate }} <span class="probation-detail__required" aria-hidden="true">*</span>
                    <p-select
                      inputId="probation-review-type"
                      formControlName="reviewType"
                      [options]="reviewTypes()"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <gl-input
                    [label]="'probation.detail.reviewDate' | translate"
                    type="date"
                    [placeholder]="'probation.dateFormatPlaceholder' | translate"
                    formControlName="reviewDate"
                    [required]="true"
                  />
                </div>

                <div class="probation-detail__row">
                  <label class="probation-detail__field" for="probation-reviewer">
                    {{ 'probation.detail.reviewer' | translate }} <span class="probation-detail__required" aria-hidden="true">*</span>
                    <p-select
                      inputId="probation-reviewer"
                      formControlName="reviewerId"
                      [options]="employees()"
                      optionLabel="fullName"
                      optionValue="id"
                      [placeholder]="'probation.detail.selectReviewerPlaceholder' | translate"
                      [filter]="true"
                      fluid
                    />
                  </label>
                  <gl-input [label]="'probation.detail.ratingLabel' | translate" type="number" formControlName="rating" />
                </div>

                <gl-input [label]="'probation.detail.notes' | translate" formControlName="notes" />

                <label class="probation-detail__field" for="probation-outcome">
                  {{ 'probation.detail.decisionLabel' | translate }}
                  <p-select
                    inputId="probation-outcome"
                    formControlName="outcome"
                    [options]="outcomes()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'probation.detail.noDecisionPlaceholder' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>

                @if (reviewForm.controls.outcome.value === 1) {
                  <gl-input
                    [label]="'probation.detail.newEndDate' | translate"
                    type="date"
                    [placeholder]="'probation.dateFormatPlaceholder' | translate"
                    formControlName="newEndDate"
                    [required]="true"
                  />
                }

                <div class="probation-detail__form-actions">
                  <gl-button [loading]="submitting()" [disabled]="reviewForm.invalid" (pressed)="submitReview()">{{
                    'probation.detail.submit' | translate
                  }}</gl-button>
                </div>
              </form>
            </section>
          }
        </div>
      } @else {
        <div class="probation-detail">
          <div class="probation-detail__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="probation-detail__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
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
  protected readonly translate = inject(TranslateService);

  protected readonly reviewTypes = computed(() => {
    this.translate.currentLang();
    return PROBATION_REVIEW_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`probation.reviewTypes.${this.statusKey(t.name)}`) }));
  });
  protected readonly outcomes = computed(() => {
    this.translate.currentLang();
    return PROBATION_OUTCOMES.map((o) => ({ value: o.value, label: this.translate.instant(`probation.outcomes.${this.statusKey(o.name)}`) }));
  });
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

  protected statusKey(value: string): string {
    return value.charAt(0).toLowerCase() + value.slice(1);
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
          this.toastService.success(this.translate.instant('probation.toast.reviewRecorded'));
          this.submitting.set(false);
          this.reviewForm.reset({ reviewType: 0 });
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('probation.toast.recordReviewFailed'));
          this.submitting.set(false);
        },
      });
  }
}
