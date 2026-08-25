import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { ClinicalWorkforceDashboard } from './dashboard.models';
import { DashboardsService } from './dashboards.service';

function firstDayOfMonth(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-01`;
}

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-hr-clinical-workforce-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Clinical Workforce Dashboard</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            Facility
            <select class="dashboard-page__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">All facilities</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            Period Start
            <input class="dashboard-page__select" type="date" [ngModel]="periodStart()" (ngModelChange)="onPeriodStartChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Period End
            <input class="dashboard-page__select" type="date" [ngModel]="periodEnd()" (ngModelChange)="onPeriodEndChange($event)" />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">Loading...</p>
        } @else if (dashboard(); as d) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Credential Compliance</span>
              <span class="dashboard-page__kpi-value">{{ d.credentialCompliancePercent === null ? '—' : (d.credentialCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">License Expirations (90d)</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="d.licenseExpirationsNext90Days > 0">
                {{ d.licenseExpirationsNext90Days }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Privilege Compliance</span>
              <span class="dashboard-page__kpi-value">{{ d.privilegeCompliancePercent === null ? '—' : (d.privilegeCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Training Compliance</span>
              <span class="dashboard-page__kpi-value">{{ d.trainingCompliancePercent === null ? '—' : (d.trainingCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">On-Call Assignments</span>
              <span class="dashboard-page__kpi-value">{{ d.onCallAssignmentCount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime Risk Findings</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="d.overtimeRiskFindingCount > 0">
                {{ d.overtimeRiskFindingCount }}
              </span>
            </div>
            @if (d.nurseCoverage; as nc) {
              <div class="dashboard-page__kpi-card">
                <span class="dashboard-page__kpi-label">Nurse Coverage Gap</span>
                <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="nc.gap > 0">
                  {{ nc.currentHeadcount }} / {{ nc.requiredHeadcount }}
                </span>
              </div>
            }
            @if (d.physicianCoverage; as pc) {
              <div class="dashboard-page__kpi-card">
                <span class="dashboard-page__kpi-label">Physician Coverage Gap</span>
                <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="pc.gap > 0">
                  {{ pc.currentHeadcount }} / {{ pc.requiredHeadcount }}
                </span>
              </div>
            }
          </div>

          <h2 class="dashboard-page__section-title">Staffing by Facility</h2>
          @if (d.staffByFacility.length === 0) {
            <p class="dashboard-page__empty">No data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Facility</th>
                    <th>Current Headcount</th>
                    <th>Current FTE</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.staffByFacility; track row.facilityId) {
                    <tr>
                      <td>{{ row.facilityName }}</td>
                      <td>{{ row.currentHeadcount }}</td>
                      <td>{{ row.currentFte | number: '1.1-1' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">Staffing by Org Unit</h2>
          @if (d.staffByOrgUnit.length === 0) {
            <p class="dashboard-page__empty">No data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Org Unit</th>
                    <th>Type</th>
                    <th>Facility</th>
                    <th>Current Headcount</th>
                    <th>Current FTE</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.staffByOrgUnit; track row.orgUnitId) {
                    <tr>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.orgUnitType }}</td>
                      <td>{{ row.facilityName ?? '—' }}</td>
                      <td>{{ row.currentHeadcount }}</td>
                      <td>{{ row.currentFte | number: '1.1-1' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">Coverage (Required vs. Current)</h2>
          @if (d.coverage.length === 0) {
            <p class="dashboard-page__empty">No staffing standard coverage data available.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Org Unit</th>
                    <th>Job</th>
                    <th>Metric Type</th>
                    <th>Required</th>
                    <th>Current</th>
                    <th>Gap</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.coverage; track row.orgUnitId + row.jobId) {
                    <tr>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.jobName }}</td>
                      <td>{{ row.metricType }}</td>
                      <td>{{ row.requiredHeadcount }}</td>
                      <td>{{ row.currentHeadcount }}</td>
                      <td [class.dashboard-page__cell--danger]="row.gap > 0">{{ row.gap }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">Skill Mix</h2>
          @if (d.skillMix.length === 0) {
            <p class="dashboard-page__empty">No data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Job</th>
                    <th>Headcount</th>
                    <th>% of Total</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.skillMix; track row.jobId) {
                    <tr>
                      <td>{{ row.jobName }}</td>
                      <td>{{ row.currentHeadcount }}</td>
                      <td>{{ row.percentOfTotal | number: '1.1-1' }}%</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">Failed to load clinical workforce dashboard.</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class ClinicalWorkforceDashboardPage {
  private readonly dashboardsService = inject(DashboardsService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly periodStart = signal(firstDayOfMonth());
  protected readonly periodEnd = signal(today());
  protected readonly dashboard = signal<ClinicalWorkforceDashboard | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.load();
  }

  protected onPeriodStartChange(value: string): void {
    this.periodStart.set(value);
    this.load();
  }

  protected onPeriodEndChange(value: string): void {
    this.periodEnd.set(value);
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.dashboardsService.getClinicalWorkforce(this.periodStart(), this.periodEnd(), this.facilityId()).subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load clinical workforce dashboard.');
        this.loading.set(false);
      },
    });
  }
}
