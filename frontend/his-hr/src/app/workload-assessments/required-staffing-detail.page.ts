import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { RequiredStaffingForAssessment } from './workload-assessment.models';
import { WorkloadAssessmentService } from './workload-assessment.service';

@Component({
  selector: 'his-hr-required-staffing-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <div class="required-staffing__header">
          <h1>Required Staffing</h1>
          <gl-button variant="secondary" routerLink="/workload-assessments">Back to Assessments</gl-button>
        </div>

        @if (loading()) {
          <p class="master-data-page__empty">Loading...</p>
        } @else if (result(); as r) {
          <div class="contract-form__status-bar">
            <span>
              <strong>{{ r.orgUnitName }}</strong> &middot; {{ r.periodStart }} to {{ r.periodEnd }}
            </span>
          </div>

          @if (r.rows.length === 0) {
            <p class="master-data-page__empty">
              No required-staffing rows -- this org unit has no active staffing standard matching a recorded metric on this assessment.
            </p>
          } @else {
            <div class="we-list__table-wrap">
              <table class="we-list__table">
                <thead>
                  <tr>
                    <th>Job</th>
                    <th>Metric Type</th>
                    <th>Metric Value</th>
                    <th>Units Per Staff</th>
                    <th>Required Headcount</th>
                    <th>Current Filled Headcount</th>
                    <th>Shortfall / Surplus</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of r.rows; track row.staffingStandardId) {
                    <tr>
                      <td>{{ row.jobName }}</td>
                      <td>{{ row.metricType }}</td>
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
          <p class="master-data-page__empty">Failed to load required staffing.</p>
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
        this.toastService.error('Failed to load required staffing.');
        this.loading.set(false);
      },
    });
  }

  protected absValue(value: number): number {
    return Math.abs(value);
  }
}
