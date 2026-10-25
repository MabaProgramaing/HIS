import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [
    AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'performanceReviews.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'performanceReviews.list.newReview' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="performance-review-employee-id">
                {{ 'performanceReviews.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="performance-review-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'performanceReviews.list.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="performance-review-cycle-id">
                {{ 'performanceReviews.list.reviewCycle' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="performance-review-cycle-id"
                  formControlName="cycleId"
                  [options]="cycles()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'performanceReviews.list.selectCycle' | translate"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="performance-review-reviewer-id">
                {{ 'performanceReviews.reviewer' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="performance-review-reviewer-id"
                  formControlName="reviewerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'performanceReviews.list.selectReviewer' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="performance-review-review-type">
                {{ 'performanceReviews.list.reviewType' | translate }}
                <p-select
                  inputId="performance-review-review-type"
                  formControlName="reviewType"
                  [options]="reviewTypeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="eval-page__row">
                <gl-input type="date" [label]="'performanceReviews.list.periodStart' | translate" formControlName="periodStart" [required]="true" placeholder="YYYY-MM-DD" />
                <gl-input type="date" [label]="'performanceReviews.list.periodEnd' | translate" formControlName="periodEnd" [required]="true" placeholder="YYYY-MM-DD" />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'performanceReviews.list.createReview' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="reviews()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'performanceReviews.list.sectionReviews' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-r>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.status)">{{ reviewStatusLabels()[r.status] || r.status }}</span>
              </ng-template>
            </gl-data-table>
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
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly reviewTypeOptions = computed(() => {
    this.translate.currentLang();
    return PERFORMANCE_REVIEW_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`performanceReviews.types.${t.translationKey}`) }));
  });
  protected readonly reviewTypeLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return Object.fromEntries(PERFORMANCE_REVIEW_TYPES.map((t) => [t.name, this.translate.instant(`performanceReviews.types.${t.translationKey}`)]));
  });
  protected readonly reviewStatusLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return {
      Draft: this.translate.instant('performanceReviews.statuses.draft'),
      InProgress: this.translate.instant('performanceReviews.statuses.inProgress'),
      Submitted: this.translate.instant('performanceReviews.statuses.submitted'),
      Acknowledged: this.translate.instant('performanceReviews.statuses.acknowledged'),
    };
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly reviews = signal<PerformanceReview[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<PerformanceReview>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('performanceReviews.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'cycle', header: this.translate.instant('performanceReviews.cycle'), cell: (row) => row.cycleName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.reviewTypeLabels()[row.reviewType] || row.reviewType },
      { key: 'period', header: this.translate.instant('performanceReviews.period'), cell: (row) => `${row.periodStart} – ${row.periodEnd}` },
      { key: 'overallScore', header: this.translate.instant('performanceReviews.overallScore'), cell: (row) => (row.overallScore ?? '—').toString() },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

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
          this.toastService.success(this.translate.instant('performanceReviews.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/performance-reviews', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('performanceReviews.toast.createFailed'));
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
