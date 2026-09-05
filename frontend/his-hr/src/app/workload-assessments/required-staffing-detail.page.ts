import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { WORKLOAD_METRIC_TYPES } from '../staffing-standards/staffing-standard.models';
import { RequiredStaffingForAssessment } from './workload-assessment.models';
import { WorkloadAssessmentService } from './workload-assessment.service';

@Component({
  selector: 'his-hr-required-staffing-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, RouterLink, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <div class="required-staffing__header">
          <h1>{{ 'workloadAssessments.requiredStaffingDetail.title' | translate }}</h1>
          <gl-button variant="secondary" routerLink="/workload-assessments">{{ 'workloadAssessments.requiredStaffingDetail.backToAssessments' | translate }}</gl-button>
        </div>

        @if (loading()) {
          <p class="master-data-page__empty">{{ 'workloadAssessments.requiredStaffingDetail.loading' | translate }}</p>
        } @else if (result(); as r) {
          <div class="contract-form__status-bar">
            <span>
              <strong>{{ r.orgUnitName }}</strong> &middot;
              {{ translate.instant('workloadAssessments.requiredStaffingDetail.periodRange', { start: r.periodStart, end: r.periodEnd }) }}
            </span>
          </div>

          @if (r.rows.length === 0) {
            <p class="master-data-page__empty">
              {{ 'workloadAssessments.requiredStaffingDetail.emptyRows' | translate }}
            </p>
          } @else {
            <div class="we-list__table-wrap">
              <table class="we-list__table">
                <thead>
                  <tr>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnJob' | translate }}</th>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnMetricType' | translate }}</th>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnMetricValue' | translate }}</th>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnUnitsPerStaff' | translate }}</th>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnRequiredHeadcount' | translate }}</th>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnCurrentFilledHeadcount' | translate }}</th>
                    <th>{{ 'workloadAssessments.requiredStaffingDetail.columnShortfallSurplus' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of r.rows; track row.staffingStandardId) {
                    <tr>
                      <td>{{ row.jobName }}</td>
                      <td>{{ metricTypeLabel(row.metricType) }}</td>
                      <td>{{ row.metricValue }}</td>
                      <td>{{ row.workloadUnitsPerStaff }}</td>
                      <td>{{ row.requiredHeadcount }}</td>
                      <td>{{ row.currentFilledHeadcount }}</td>
                      <td>
                        <span
                          class="required-staffing__badge"
                          [class.required-staffing__badge--shortfall]="row.shortfallOrSurplus > 0"
                          [class.required-staffing__badge--surplus]="row.shortfallOrSurplus <= 0"
                        >
                          {{ row.shortfallOrSurplus > 0 ? '-' : '+' }}{{ absValue(row.shortfallOrSurplus) }}
                        </span>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="master-data-page__empty">{{ 'workloadAssessments.requiredStaffingDetail.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: [
    '../contracts/contract-form.page.scss',
    '../workforce-establishments/workforce-establishment-list.page.scss',
    '../oppe/oppe.page.scss',
    './required-staffing-detail.page.scss',
  ],
})
export class RequiredStaffingDetailPage {
  private readonly assessmentService = inject(WorkloadAssessmentService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly result = signal<RequiredStaffingForAssessment | null>(null);
  protected readonly loading = signal(true);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (!id) {
      this.router.navigate(['/workload-assessments']);
      return;
    }

    this.assessmentService.getRequiredStaffing(id).subscribe({
      next: (result) => {
        this.result.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workloadAssessments.requiredStaffingDetail.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected absValue(value: number): number {
    return Math.abs(value);
  }

  protected metricTypeLabel(name: string): string {
    const metric = WORKLOAD_METRIC_TYPES.find((m) => m.name === name);
    return metric ? this.translate.instant(`staffingStandards.metricTypes.${metric.translationKey}`) : name;
  }
}
