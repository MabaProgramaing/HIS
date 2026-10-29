import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PERFORMANCE_REVIEW_TYPES, PerformanceReview } from './performance-reviews.models';
import { PerformanceReviewService } from './performance-reviews.service';

@Component({
  selector: 'his-hr-performance-review-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (review(); as r) {
        <div class="contract-form">
          <h1>{{ r.employeeName }} — {{ 'performanceReviews.detail.title' | translate: { type: reviewTypeLabels()[r.reviewType] || r.reviewType } }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(r.status)">{{ reviewStatusLabels()[r.status] || r.status }}</span>
              @if (r.overallScore !== null) { &middot; {{ 'performanceReviews.overallScore' | translate }}: <strong>{{ r.overallScore }}</strong> }
            </span>
            <div class="contract-form__status-actions">
              @if (r.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="start()">{{ 'performanceReviews.detail.start' | translate }}</gl-button>
              }
              @if (r.status === 'SelfReview') {
                <gl-button [loading]="actionLoading()" (pressed)="skipSelfAssessment()">{{ 'performanceReviews.detail.skipSelfAssessment' | translate }}</gl-button>
              }
              @if (r.status === 'InProgress' && hasAllScores(r)) {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">{{ 'performanceReviews.detail.submit' | translate }}</gl-button>
              }
              @if (r.status === 'Calibration') {
                <gl-button [loading]="actionLoading()" (pressed)="completeCalibration()">{{ 'performanceReviews.detail.completeCalibration' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (r.status === 'SelfReview') {
            <section class="contract-form__card">
              <p>{{ 'performanceReviews.detail.awaitingSelfAssessment' | translate }}</p>
            </section>
          }

          @if (r.status === 'Calibration') {
            <section class="contract-form__card">
              <p>{{ 'performanceReviews.detail.awaitingCalibration' | translate }}</p>
            </section>
          }

          @if (r.status === 'InProgress') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'performanceReviews.detail.sectionRecordScores' | translate }}</div>
              <form (ngSubmit)="saveScores(r)" class="master-data-page__form">
                <pf-dynamic-form [definition]="scoresDefinition()" [form]="scoresForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="savingScores()" [disabled]="!scoresFormState.valid()" (pressed)="saveScores(r)">{{ 'performanceReviews.detail.saveScores' | translate }}</gl-button>
                </div>
              </form>
            </section>
          }

          @if (r.status === 'Submitted') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'performanceReviews.detail.sectionAcknowledge' | translate }}</div>
              <gl-input [multiline]="true"
                [label]="'performanceReviews.ratings.employeeComments' | translate"
                [(ngModel)]="employeeCommentsInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'performanceReviews.optionalPlaceholder' | translate"
              />
              <div class="contract-form__status-actions">
                <gl-button [loading]="actionLoading()" (pressed)="acknowledge()">{{ 'performanceReviews.detail.acknowledge' | translate }}</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'performanceReviews.detail.sectionDetails' | translate }}</div>
            <p>{{ 'performanceReviews.cycle' | translate }}: {{ r.cycleName }}</p>
            <p>{{ 'performanceReviews.reviewer' | translate }}: {{ r.reviewerName }}</p>
            <p>{{ 'performanceReviews.period' | translate }}: {{ r.periodStart }} – {{ r.periodEnd }}</p>
            <p>
              {{ 'performanceReviews.ratings.goals' | translate }}: {{ r.goalsScore ?? '—' }} &middot;
              {{ 'performanceReviews.ratings.competencies' | translate }}: {{ r.competenciesScore ?? '—' }} &middot;
              {{ 'performanceReviews.ratings.behavior' | translate }}: {{ r.behaviorScore ?? '—' }} &middot;
              {{ 'performanceReviews.ratings.attendance' | translate }}: {{ r.attendanceScore ?? '—' }}
            </p>
            @if (r.managerComments) { <p>{{ 'performanceReviews.ratings.managerComments' | translate }}: {{ r.managerComments }}</p> }
            @if (r.employeeComments) { <p>{{ 'performanceReviews.ratings.employeeComments' | translate }}: {{ r.employeeComments }}</p> }
          </section>

          @if (r.selfAssessmentSubmittedAt || r.selfAssessmentSkipped) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'performanceReviews.detail.sectionSelfAssessment' | translate }}</div>
              @if (r.selfAssessmentSkipped) {
                <p>{{ 'performanceReviews.detail.selfAssessmentSkipped' | translate }}</p>
              } @else {
                <p>
                  {{ 'performanceReviews.ratings.goals' | translate }}: {{ r.selfGoalsScore ?? '—' }} &middot;
                  {{ 'performanceReviews.ratings.competencies' | translate }}: {{ r.selfCompetenciesScore ?? '—' }} &middot;
                  {{ 'performanceReviews.ratings.behavior' | translate }}: {{ r.selfBehaviorScore ?? '—' }} &middot;
                  {{ 'performanceReviews.ratings.attendance' | translate }}: {{ r.selfAttendanceScore ?? '—' }}
                </p>
                @if (r.selfAssessmentComments) { <p>{{ r.selfAssessmentComments }}</p> }
              }
            </section>
          }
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
export class PerformanceReviewDetailPage {
  private readonly reviewService = inject(PerformanceReviewService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly review = signal<PerformanceReview | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly savingScores = signal(false);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly reviewTypeLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return Object.fromEntries(PERFORMANCE_REVIEW_TYPES.map((t) => [t.name, this.translate.instant(`performanceReviews.types.${t.translationKey}`)]));
  });
  protected readonly reviewStatusLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return {
      Draft: this.translate.instant('performanceReviews.statuses.draft'),
      SelfReview: this.translate.instant('performanceReviews.statuses.selfReview'),
      InProgress: this.translate.instant('performanceReviews.statuses.inProgress'),
      Calibration: this.translate.instant('performanceReviews.statuses.calibration'),
      Submitted: this.translate.instant('performanceReviews.statuses.submitted'),
      Acknowledged: this.translate.instant('performanceReviews.statuses.acknowledged'),
    };
  });

  protected employeeCommentsInput = '';

  private static readonly SCORES_FIELDS: readonly FieldDefinition[] = [
    { key: 'goalsScore', fieldType: 'number', required: true },
    { key: 'competenciesScore', fieldType: 'number', required: true },
    { key: 'behaviorScore', fieldType: 'number', required: true },
    { key: 'attendanceScore', fieldType: 'number', required: true },
    { key: 'managerComments', fieldType: 'textarea' },
  ];

  protected readonly scoresForm = buildFormGroup({ id: 'review-scores', fields: PerformanceReviewDetailPage.SCORES_FIELDS });
  protected readonly scoresFormState = trackFormInstanceState(this.scoresForm);

  protected readonly scoresDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'review-scores',
      fields: [
        { ...PerformanceReviewDetailPage.SCORES_FIELDS[0], label: this.translate.instant('performanceReviews.ratings.goalsScoreLabel') },
        { ...PerformanceReviewDetailPage.SCORES_FIELDS[1], label: this.translate.instant('performanceReviews.ratings.competenciesScoreLabel') },
        { ...PerformanceReviewDetailPage.SCORES_FIELDS[2], label: this.translate.instant('performanceReviews.ratings.behaviorScoreLabel') },
        { ...PerformanceReviewDetailPage.SCORES_FIELDS[3], label: this.translate.instant('performanceReviews.ratings.attendanceScoreLabel') },
        { ...PerformanceReviewDetailPage.SCORES_FIELDS[4], label: this.translate.instant('performanceReviews.ratings.managerComments'), props: { placeholder: this.translate.instant('performanceReviews.optionalPlaceholder') } },
      ],
    };
  });

  private reviewId!: string;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.reviewId = id;
        this.load();
      }
    });
  }

  protected hasAllScores(review: PerformanceReview): boolean {
    return review.goalsScore !== null && review.competenciesScore !== null && review.behaviorScore !== null && review.attendanceScore !== null;
  }

  private load(): void {
    this.employeeCommentsInput = '';
    this.reviewService.getById(this.reviewId).subscribe((review) => this.review.set(review));
  }

  protected start(): void {
    this.runLifecycleAction(this.reviewService.start(this.reviewId), this.translate.instant('performanceReviews.toast.started'));
  }

  protected skipSelfAssessment(): void {
    this.runLifecycleAction(this.reviewService.skipSelfAssessment(this.reviewId), this.translate.instant('performanceReviews.toast.selfAssessmentSkipped'));
  }

  protected completeCalibration(): void {
    this.runLifecycleAction(this.reviewService.completeCalibration(this.reviewId), this.translate.instant('performanceReviews.toast.calibrationCompleted'));
  }

  protected saveScores(review: PerformanceReview): void {
    if (this.scoresForm.invalid) {
      return;
    }

    const value = this.scoresForm.getRawValue();
    this.savingScores.set(true);

    this.reviewService.recordScores(review.id, { ...value, managerComments: value.managerComments || null }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceReviews.toast.scoresRecorded'));
        this.savingScores.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceReviews.toast.recordScoresFailed'));
        this.savingScores.set(false);
      },
    });
  }

  protected submit(): void {
    this.runLifecycleAction(this.reviewService.submit(this.reviewId), this.translate.instant('performanceReviews.toast.submitted'));
  }

  protected acknowledge(): void {
    this.actionLoading.set(true);

    this.reviewService.acknowledge(this.reviewId, this.employeeCommentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceReviews.toast.acknowledged'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceReviews.toast.actionInvalid'));
        this.actionLoading.set(false);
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
        this.toastService.error(this.translate.instant('performanceReviews.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
