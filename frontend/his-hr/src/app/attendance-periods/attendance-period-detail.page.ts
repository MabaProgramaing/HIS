import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, SkeletonComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { AttendancePeriod, AttendancePeriodException } from './attendance-period.models';
import { AttendancePeriodService } from './attendance-period.service';

/** Maps the raw `AttendancePeriod.status` value (matches GreenLand.Domain.Entities.Hr.AttendancePeriodStatus.ToString()) to `attendancePeriods.statuses.*`. */
const PERIOD_STATUS_TRANSLATION_KEYS: Record<string, string> = {
  Open: 'open',
  Review: 'review',
  Closed: 'closed',
  Exported: 'exported',
};

@Component({
  selector: 'his-hr-attendance-period-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DataTableComponent, SkeletonComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (period(); as p) {
        <div class="contract-form">
          <h1>{{ translate.instant('attendancePeriods.detail.title', { facility: p.facilityName, start: p.periodStart, end: p.periodEnd }) }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(p.status)">{{ statusLabel(p.status) }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (p.status === 'Open') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForReview()">{{ 'attendancePeriods.detail.actions.submitForReview' | translate }}</gl-button>
              }
              @if (p.status === 'Review') {
                <gl-button [loading]="actionLoading()" (pressed)="close()">{{ 'attendancePeriods.detail.actions.close' | translate }}</gl-button>
              }
              @if (p.status === 'Closed') {
                <gl-button [loading]="actionLoading()" (pressed)="markExported()">{{ 'attendancePeriods.detail.actions.markExported' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <gl-data-table
              [items]="exceptions()"
              [columns]="exceptionColumns()"
              [lazy]="false"
              [title]="'attendancePeriods.detail.exceptionsSectionTitle' | translate"
            />
          </section>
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
export class AttendancePeriodDetailPage {
  private readonly periodService = inject(AttendancePeriodService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly period = signal<AttendancePeriod | null>(null);
  protected readonly exceptions = signal<AttendancePeriodException[]>([]);

  protected readonly exceptionColumns = computed<DataTableColumn<AttendancePeriodException>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employeeNumber', header: this.translate.instant('attendancePeriods.detail.columns.employeeNumber'), alwaysVisible: true, cell: (row) => row.employeeNumber },
      { key: 'employeeName', header: this.translate.instant('attendancePeriods.detail.columns.employeeName'), cell: (row) => row.employeeName },
      { key: 'date', header: this.translate.instant('attendancePeriods.detail.columns.date'), cell: (row) => row.attendanceDate },
      {
        key: 'reason',
        header: this.translate.instant('attendancePeriods.detail.columns.reason'),
        cell: (row) =>
          [
            row.hasMissingPunch ? this.translate.instant('attendancePeriods.detail.missingPunch') : '',
            row.isAbsent ? this.translate.instant('attendancePeriods.detail.absent') : '',
          ]
            .filter(Boolean)
            .join(' '),
      },
    ];
  });
  protected readonly actionLoading = signal(false);
  protected readonly badgeTone = statusBadgeTone;

  private periodId!: string;

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.periodId = id;
        this.load();
      }
    });
  }

  protected statusLabel(status: string): string {
    const key = PERIOD_STATUS_TRANSLATION_KEYS[status] ?? status;
    return this.translate.instant(`attendancePeriods.statuses.${key}`);
  }

  private load(): void {
    this.periodService.getById(this.periodId).subscribe((period) => this.period.set(period));
    this.loadExceptions();
  }

  private loadExceptions(): void {
    this.periodService.listExceptions(this.periodId).subscribe((exceptions) => this.exceptions.set([...exceptions]));
  }

  protected submitForReview(): void {
    this.actionLoading.set(true);

    this.periodService.submitForReview(this.periodId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('attendancePeriods.detail.toast.submittedForReview'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendancePeriods.detail.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected close(): void {
    this.actionLoading.set(true);

    this.periodService.close(this.periodId).subscribe({
      next: (result) => {
        this.toastService.success(
          result.unresolvedExceptionCount > 0
            ? this.translate.instant('attendancePeriods.detail.toast.closedWithExceptions', { count: result.unresolvedExceptionCount })
            : this.translate.instant('attendancePeriods.detail.toast.closed'),
        );
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendancePeriods.detail.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected markExported(): void {
    this.actionLoading.set(true);

    this.periodService.markExported(this.periodId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('attendancePeriods.detail.toast.exported'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendancePeriods.detail.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
