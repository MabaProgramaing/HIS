import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, SkeletonComponent, statusBadgeTone, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { SURVEY_QUESTION_TYPES, SURVEY_STATUSES, SURVEY_TYPES, SurveyDetail, SurveyResults } from './survey.models';
import { SurveyService } from './survey.service';

@Component({
  selector: 'his-hr-survey-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, SkeletonComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="contract-form">
          <h1>{{ d.survey.title }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.type' | translate }}: {{ surveyTypeLabel(d.survey.surveyType) }} &middot;
              {{ (d.survey.isAnonymous ? 'surveys.detail.anonymous' : 'surveys.detail.notAnonymous') | translate }} &middot;
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(d.survey.status)">{{ statusLabel(d.survey.status) }}</span>
              @if (d.survey.opensAt) { &middot; {{ 'surveys.detail.opensLabel' | translate }} {{ d.survey.opensAt.substring(0, 10) }} }
              @if (d.survey.closesAt) { &middot; {{ 'surveys.detail.closesLabel' | translate }} {{ d.survey.closesAt.substring(0, 10) }} }
            </span>
            <div class="contract-form__status-actions">
              @if (d.survey.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">{{ 'surveys.detail.publishButton' | translate }}</gl-button>
              }
              @if (d.survey.status === 'Active') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="close()">{{ 'surveys.detail.closeButton' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'surveys.questionsTitle' | translate }}</div>
            <div class="privilege-detail__list">
              @for (q of d.questions; track q.id) {
                <div class="privilege-detail__item">
                  <span>{{ q.displayOrder }}. {{ q.text }}</span>
                  <span class="privilege-detail__empty">{{ questionTypeLabel(q.questionType) }}</span>
                </div>
              }
            </div>
          </section>

          @if (results(); as r) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ translate.instant('surveys.detail.resultsTitle', { count: r.totalResponses }) }}</div>

              @if (r.totalResponses === 0) {
                <p class="privilege-detail__empty">{{ 'surveys.detail.noResponses' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'surveys.detail.columnQuestion' | translate }}</th>
                        <th>{{ 'common.type' | translate }}</th>
                        <th>{{ 'surveys.detail.columnAnswers' | translate }}</th>
                        <th>{{ 'surveys.detail.columnAggregate' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (qr of r.questionResults; track qr.questionId) {
                        <tr>
                          <td>{{ qr.text }}</td>
                          <td>{{ questionTypeLabel(qr.questionType) }}</td>
                          <td>{{ qr.answerCount }}</td>
                          <td>
                            @if (qr.averageRating !== null) {
                              {{ 'surveys.detail.averageLabel' | translate }}: {{ qr.averageRating.toFixed(2) }} / 5
                            } @else if (qr.yesCount !== null) {
                              {{ 'surveys.yes' | translate }}: {{ qr.yesCount }} &middot; {{ 'surveys.no' | translate }}: {{ qr.noCount }}
                            } @else {
                              —
                            }
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              @if (d.survey.isAnonymous) {
                <p class="privilege-detail__empty">
                  {{ 'surveys.detail.anonymousNotice' | translate }}
                </p>
              } @else if (r.individualResponses && r.individualResponses.length > 0) {
                <div class="contract-form__section-title">{{ 'surveys.detail.individualResponsesTitle' | translate }}</div>
                <div class="privilege-detail__list">
                  @for (ir of r.individualResponses; track ir.responseId) {
                    <div class="privilege-detail__item">
                      <div class="privilege-detail__item-header">
                        <span><strong>{{ ir.respondingEmployeeName ?? ('surveys.detail.unknownEmployee' | translate) }}</strong></span>
                        <span>{{ ir.submittedAt.substring(0, 10) }}</span>
                      </div>
                      @for (a of ir.answers; track a.questionId) {
                        <span>{{ a.questionText }}: {{ a.answerRating ?? a.answerText ?? '—' }}</span>
                      }
                    </div>
                  }
                </div>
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
export class SurveyDetailPage {
  private readonly surveyService = inject(SurveyService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly detail = signal<SurveyDetail | null>(null);
  protected readonly results = signal<SurveyResults | null>(null);
  protected readonly actionLoading = signal(false);

  protected readonly badgeTone = statusBadgeTone;

  private surveyId!: string;

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.surveyId = id;
        this.load();
      }
    });
  }

  protected surveyTypeLabel(name: string): string {
    const type = SURVEY_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`surveys.types.${type.translationKey}`) : name;
  }

  protected questionTypeLabel(name: string): string {
    const type = SURVEY_QUESTION_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`surveys.questionTypes.${type.translationKey}`) : name;
  }

  protected statusLabel(value: string): string {
    const status = SURVEY_STATUSES.find((s) => s.value === value);
    return status ? this.translate.instant(`surveys.statuses.${status.translationKey}`) : value;
  }

  private load(): void {
    this.surveyService.getById(this.surveyId).subscribe({
      next: (detail) => this.detail.set(detail),
      error: (error: AppError) => this.toastService.error(error.detail),
    });

    this.surveyService.getResults(this.surveyId).subscribe({
      next: (results) => this.results.set(results),
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }

  protected publish(): void {
    this.actionLoading.set(true);

    this.surveyService.publish(this.surveyId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('surveys.toast.published'));
        this.actionLoading.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.actionLoading.set(false);
      },
    });
  }

  protected close(): void {
    this.actionLoading.set(true);

    this.surveyService.close(this.surveyId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('surveys.toast.closed'));
        this.actionLoading.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.actionLoading.set(false);
      },
    });
  }
}
