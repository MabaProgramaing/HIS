import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PROBATION_OUTCOMES, PROBATION_REVIEW_TYPES, ProbationRecordDetail } from './probation.models';
import { ProbationService } from './probation.service';

@Component({
  selector: 'his-hr-probation-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, SkeletonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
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

              <form (ngSubmit)="submitReview()" class="probation-detail__form">
                <pf-dynamic-form [definition]="formDefinition()" [form]="reviewForm" />

                <div class="probation-detail__form-actions">
                  <gl-button [loading]="submitting()" [disabled]="!formState.valid()" (pressed)="submitReview()">{{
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
  protected readonly translate = inject(TranslateService);

  protected readonly reviewTypes = computed(() => {
    this.translate.currentLang();
    return PROBATION_REVIEW_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`probation.reviewTypes.${this.statusKey(t.name)}`) }));
  });
  protected readonly reviewTypeFieldOptions = computed<readonly FieldOption[]>(() => this.reviewTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly outcomes = computed(() => {
    this.translate.currentLang();
    return PROBATION_OUTCOMES.map((o) => ({ value: o.value, label: this.translate.instant(`probation.outcomes.${this.statusKey(o.name)}`) }));
  });
  protected readonly outcomeFieldOptions = computed<readonly FieldOption[]>(() => this.outcomes().map((o) => ({ id: String(o.value), label: o.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly record = signal<ProbationRecordDetail | null>(null);
  protected readonly submitting = signal(false);
  protected readonly outcomeValue = signal<string | null>(null);

  private recordId: string;

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'reviewType', fieldType: 'select', required: true },
    { key: 'reviewDate', fieldType: 'date', required: true },
    { key: 'reviewerId', fieldType: 'select', required: true },
    { key: 'rating', fieldType: 'number' },
    { key: 'notes', fieldType: 'textarea' },
    { key: 'outcome', fieldType: 'select' },
    { key: 'newEndDate', fieldType: 'date' },
  ];

  protected readonly reviewForm = buildFormGroup({ id: 'probation-review', fields: ProbationDetailPage.FIELDS }, { reviewType: '0' });
  protected readonly formState = trackFormInstanceState(this.reviewForm);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [
      { ...ProbationDetailPage.FIELDS[0], label: this.translate.instant('probation.detail.reviewType'), props: { options: this.reviewTypeFieldOptions() } },
      { ...ProbationDetailPage.FIELDS[1], label: this.translate.instant('probation.detail.reviewDate'), props: { placeholder: this.translate.instant('probation.dateFormatPlaceholder') } },
      { ...ProbationDetailPage.FIELDS[2], label: this.translate.instant('probation.detail.reviewer'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('probation.detail.selectReviewerPlaceholder') } },
      { ...ProbationDetailPage.FIELDS[3], label: this.translate.instant('probation.detail.ratingLabel') },
      { ...ProbationDetailPage.FIELDS[4], label: this.translate.instant('probation.detail.notes') },
      { ...ProbationDetailPage.FIELDS[5], label: this.translate.instant('probation.detail.decisionLabel'), props: { options: this.outcomeFieldOptions(), showClear: true, placeholder: this.translate.instant('probation.detail.noDecisionPlaceholder') } },
    ];

    if (this.outcomeValue() === '1') {
      fields.push({ ...ProbationDetailPage.FIELDS[6], label: this.translate.instant('probation.detail.newEndDate'), props: { placeholder: this.translate.instant('probation.dateFormatPlaceholder') } });
    }

    return { id: 'probation-review', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.recordId = this.route.snapshot.paramMap.get('id') as string;
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.reviewForm.controls['outcome'].valueChanges.subscribe((value) => this.outcomeValue.set(value as string | null));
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
          reviewType: Number(value.reviewType),
          reviewDate: value.reviewDate,
          reviewerId: value.reviewerId,
          rating: value.rating,
          notes: value.notes,
          outcome: value.outcome === null ? null : Number(value.outcome),
          newEndDate: value.newEndDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('probation.toast.reviewRecorded'));
          this.submitting.set(false);
          this.reviewForm.reset({ reviewType: '0' });
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('probation.toast.recordReviewFailed'));
          this.submitting.set(false);
        },
      });
  }
}
