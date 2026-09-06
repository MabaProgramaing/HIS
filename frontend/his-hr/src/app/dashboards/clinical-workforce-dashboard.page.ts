import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'dashboards.clinicalWorkforce.title' | translate }}</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'common.facility' | translate }}
            <select class="dashboard-page__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">{{ 'dashboards.common.allFacilities' | translate }}</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          <label class="dashboard-page__field">
            {{ 'dashboards.common.periodStart' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="periodStart()" (ngModelChange)="onPeriodStartChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'dashboards.common.periodEnd' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="periodEnd()" (ngModelChange)="onPeriodEndChange($event)" />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'dashboards.common.loading' | translate }}</p>
        } @else if (dashboard(); as d) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.credentialCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.credentialCompliancePercent === null ? '—' : (d.credentialCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.licenseExpirations90d' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="d.licenseExpirationsNext90Days > 0">
                {{ d.licenseExpirationsNext90Days }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.privilegeCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.privilegeCompliancePercent === null ? '—' : (d.privilegeCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.trainingCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.trainingCompliancePercent === null ? '—' : (d.trainingCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.onCallAssignments' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.onCallAssignmentCount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.overtimeRiskFindings' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="d.overtimeRiskFindingCount > 0">
                {{ d.overtimeRiskFindingCount }}
              </span>
            </div>
            @if (d.nurseCoverage; as nc) {
              <div class="dashboard-page__kpi-card">
                <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.nurseCoverageGap' | translate }}</span>
                <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="nc.gap > 0">
                  {{ nc.currentHeadcount }} / {{ nc.requiredHeadcount }}
                </span>
              </div>
            }
            @if (d.physicianCoverage; as pc) {
              <div class="dashboard-page__kpi-card">
                <span class="dashboard-page__kpi-label">{{ 'dashboards.clinicalWorkforce.kpis.physicianCoverageGap' | translate }}</span>
                <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="pc.gap > 0">
                  {{ pc.currentHeadcount }} / {{ pc.requiredHeadcount }}
                </span>
              </div>
            }
          </div>

          <h2 class="dashboard-page__section-title">{{ 'dashboards.clinicalWorkforce.sections.staffByFacility' | translate }}</h2>
          @if (d.staffByFacility.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.common.noData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'common.facility' | translate }}</th>
                    <th>{{ 'dashboards.common.currentHeadcount' | translate }}</th>
                    <th>{{ 'dashboards.common.currentFte' | translate }}</th>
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

          <h2 class="dashboard-page__section-title">{{ 'dashboards.clinicalWorkforce.sections.staffByOrgUnit' | translate }}</h2>
          @if (d.staffByOrgUnit.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.common.noData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'dashboards.common.orgUnit' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'common.facility' | translate }}</th>
                    <th>{{ 'dashboards.common.currentHeadcount' | translate }}</th>
                    <th>{{ 'dashboards.common.currentFte' | translate }}</th>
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

          <h2 class="dashboard-page__section-title">{{ 'dashboards.clinicalWorkforce.sections.coverage' | translate }}</h2>
          @if (d.coverage.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.clinicalWorkforce.noCoverageData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'dashboards.common.orgUnit' | translate }}</th>
                    <th>{{ 'dashboards.common.job' | translate }}</th>
                    <th>{{ 'dashboards.clinicalWorkforce.table.metricType' | translate }}</th>
                    <th>{{ 'dashboards.common.required' | translate }}</th>
                    <th>{{ 'dashboards.common.current' | translate }}</th>
                    <th>{{ 'dashboards.common.gap' | translate }}</th>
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

          <h2 class="dashboard-page__section-title">{{ 'dashboards.clinicalWorkforce.sections.skillMix' | translate }}</h2>
          @if (d.skillMix.length === 0) {
            <p class="dashboard-page__empty">{{ 'dashboards.common.noData' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'dashboards.common.job' | translate }}</th>
                    <th>{{ 'dashboards.common.headcount' | translate }}</th>
                    <th>{{ 'dashboards.clinicalWorkforce.table.percentOfTotal' | translate }}</th>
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
          <p class="dashboard-page__empty">{{ 'dashboards.clinicalWorkforce.toast.loadFailed' | translate }}</p>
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
  protected readonly translate = inject(TranslateService);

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
        this.toastService.error(this.translate.instant('dashboards.clinicalWorkforce.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
