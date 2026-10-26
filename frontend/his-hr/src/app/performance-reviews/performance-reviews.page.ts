import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'performanceReviews.list.createReview' | translate }}</gl-button>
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
  protected readonly reviewTypeFieldOptions = computed<readonly FieldOption[]>(() => this.reviewTypeOptions().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly cycleFieldOptions = computed<readonly FieldOption[]>(() => this.cycles().map((c) => ({ id: c.id, label: c.name })));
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

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'cycleId', fieldType: 'select', required: true },
    { key: 'reviewerId', fieldType: 'select', required: true },
    { key: 'reviewType', fieldType: 'select' },
    { key: 'periodStart', fieldType: 'date', required: true },
    { key: 'periodEnd', fieldType: 'date', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'performance-review', fields: PerformanceReviewsPage.FIELDS }, { reviewType: '0' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'performance-review',
      fields: [
        { ...PerformanceReviewsPage.FIELDS[0], label: this.translate.instant('performanceReviews.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('performanceReviews.list.selectEmployee') } },
        { ...PerformanceReviewsPage.FIELDS[1], label: this.translate.instant('performanceReviews.list.reviewCycle'), props: { options: this.cycleFieldOptions(), placeholder: this.translate.instant('performanceReviews.list.selectCycle') } },
        { ...PerformanceReviewsPage.FIELDS[2], label: this.translate.instant('performanceReviews.reviewer'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('performanceReviews.list.selectReviewer') } },
        { ...PerformanceReviewsPage.FIELDS[3], label: this.translate.instant('performanceReviews.list.reviewType'), props: { options: this.reviewTypeFieldOptions() } },
        { ...PerformanceReviewsPage.FIELDS[4], label: this.translate.instant('performanceReviews.list.periodStart'), props: { placeholder: 'YYYY-MM-DD' } },
        { ...PerformanceReviewsPage.FIELDS[5], label: this.translate.instant('performanceReviews.list.periodEnd'), props: { placeholder: 'YYYY-MM-DD' } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
          reviewType: Number(value.reviewType),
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
