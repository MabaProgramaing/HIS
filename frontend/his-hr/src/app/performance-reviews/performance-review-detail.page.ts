import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PerformanceReview } from './performance-reviews.models';
import { PerformanceReviewService } from './performance-reviews.service';

@Component({
  selector: 'his-hr-performance-review-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (review(); as r) {
        <div class="contract-form">
          <h1>{{ r.employeeName }} — {{ r.reviewType }} Review</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ r.status }}</strong>
              @if (r.overallScore !== null) { &middot; Overall Score: <strong>{{ r.overallScore }}</strong> }
            </span>
            <div class="contract-form__status-actions">
              @if (r.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="start()">Start</gl-button>
              }
              @if (r.status === 'InProgress' && hasAllScores(r)) {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">Submit</gl-button>
              }
            </div>
          </div>

          @if (r.status === 'InProgress') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Record Scores</div>
              <form [formGroup]="scoresForm" (ngSubmit)="saveScores(r)" class="master-data-page__form">
                <div class="contract-form__row">
                  <gl-input label="Goals Score" type="number" formControlName="goalsScore" [required]="true" />
                  <gl-input label="Competencies Score" type="number" formControlName="competenciesScore" [required]="true" />
                </div>
                <div class="contract-form__row">
                  <gl-input label="Behavior Score" type="number" formControlName="behaviorScore" [required]="true" />
                  <gl-input label="Attendance Score" type="number" formControlName="attendanceScore" [required]="true" />
                </div>
                <gl-input label="Manager Comments" formControlName="managerComments" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="savingScores()" [disabled]="scoresForm.invalid" (pressed)="saveScores(r)">Save Scores</gl-button>
                </div>
              </form>
            </section>
          }

          @if (r.status === 'Submitted') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Acknowledge</div>
              <gl-input label="Employee Comments" [(ngModel)]="employeeCommentsInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              <div class="contract-form__status-actions">
                <gl-button [loading]="actionLoading()" (pressed)="acknowledge()">Acknowledge</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Cycle: {{ r.cycleName }}</p>
            <p>Reviewer: {{ r.reviewerName }}</p>
            <p>Period: {{ r.periodStart }} – {{ r.periodEnd }}</p>
            <p>Goals: {{ r.goalsScore ?? '—' }} &middot; Competencies: {{ r.competenciesScore ?? '—' }} &middot; Behavior: {{ r.behaviorScore ?? '—' }} &middot; Attendance: {{ r.attendanceScore ?? '—' }}</p>
            @if (r.managerComments) { <p>Manager Comments: {{ r.managerComments }}</p> }
            @if (r.employeeComments) { <p>Employee Comments: {{ r.employeeComments }}</p> }
          </section>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly review = signal<PerformanceReview | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly savingScores = signal(false);

  protected employeeCommentsInput = '';

  protected readonly scoresForm = this.formBuilder.nonNullable.group({
    goalsScore: [0, Validators.required],
    competenciesScore: [0, Validators.required],
    behaviorScore: [0, Validators.required],
    attendanceScore: [0, Validators.required],
    managerComments: [''],
  });

  private reviewId!: string;

  constructor() {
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
    this.runLifecycleAction(this.reviewService.start(this.reviewId), 'Review started.');
  }

  protected saveScores(review: PerformanceReview): void {
    if (this.scoresForm.invalid) {
      return;
    }

    const value = this.scoresForm.getRawValue();
    this.savingScores.set(true);

    this.reviewService.recordScores(review.id, { ...value, managerComments: value.managerComments || null }).subscribe({
      next: () => {
        this.toastService.success('Scores recorded.');
        this.savingScores.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record scores.');
        this.savingScores.set(false);
      },
    });
  }

  protected submit(): void {
    this.runLifecycleAction(this.reviewService.submit(this.reviewId), 'Review submitted.');
  }

  protected acknowledge(): void {
    this.actionLoading.set(true);

    this.reviewService.acknowledge(this.reviewId, this.employeeCommentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Review acknowledged.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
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
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }
}
