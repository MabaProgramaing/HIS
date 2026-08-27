import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService, type AppError } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { SurveyDetail, SurveyResults } from './survey.models';
import { SurveyService } from './survey.service';

@Component({
  selector: 'his-hr-survey-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="contract-form">
          <h1>{{ d.survey.title }}</h1>

          <div class="contract-form__status-bar">
            <span>
              Type: {{ d.survey.surveyType }} &middot; {{ d.survey.isAnonymous ? 'Anonymous' : 'Not anonymous' }} &middot;
              Status: <strong>{{ d.survey.status }}</strong>
              @if (d.survey.opensAt) { &middot; Opens {{ d.survey.opensAt.substring(0, 10) }} }
              @if (d.survey.closesAt) { &middot; Closes {{ d.survey.closesAt.substring(0, 10) }} }
            </span>
            <div class="contract-form__status-actions">
              @if (d.survey.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="publish()">Publish</gl-button>
              }
              @if (d.survey.status === 'Active') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="close()">Close</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Questions</div>
            <div class="privilege-detail__list">
              @for (q of d.questions; track q.id) {
                <div class="privilege-detail__item">
                  <span>{{ q.displayOrder }}. {{ q.text }}</span>
                  <span class="privilege-detail__empty">{{ q.questionType }}</span>
                </div>
              }
            </div>
          </section>

          @if (results(); as r) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Results ({{ r.totalResponses }} response(s))</div>

              @if (r.totalResponses === 0) {
                <p class="privilege-detail__empty">No responses submitted yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Question</th>
                        <th>Type</th>
                        <th>Answers</th>
                        <th>Aggregate</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (qr of r.questionResults; track qr.questionId) {
                        <tr>
                          <td>{{ qr.text }}</td>
                          <td>{{ qr.questionType }}</td>
                          <td>{{ qr.answerCount }}</td>
                          <td>
                            @if (qr.averageRating !== null) {
                              Average: {{ qr.averageRating.toFixed(2) }} / 5
                            } @else if (qr.yesCount !== null) {
                              Yes: {{ qr.yesCount }} &middot; No: {{ qr.noCount }}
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
                  This survey is anonymous — individual responses are never attributed to a respondent and are not shown here.
                </p>
              } @else if (r.individualResponses && r.individualResponses.length > 0) {
                <div class="contract-form__section-title">Individual Responses</div>
                <div class="privilege-detail__list">
                  @for (ir of r.individualResponses; track ir.responseId) {
                    <div class="privilege-detail__item">
                      <div class="privilege-detail__item-header">
                        <span><strong>{{ ir.respondingEmployeeName ?? 'Unknown employee' }}</strong></span>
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
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class SurveyDetailPage {
  private readonly surveyService = inject(SurveyService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly detail = signal<SurveyDetail | null>(null);
  protected readonly results = signal<SurveyResults | null>(null);
  protected readonly actionLoading = signal(false);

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
        this.toastService.success('Survey published.');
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
        this.toastService.success('Survey closed.');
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
