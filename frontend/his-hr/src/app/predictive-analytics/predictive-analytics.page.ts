import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { PredictiveAnalyticsSummary } from './predictive-analytics.models';
import { PredictiveAnalyticsService } from './predictive-analytics.service';

@Component({
  selector: 'his-hr-predictive-analytics-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Predictive Analytics</h1>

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

          @if (facilityId()) {
            <label class="dashboard-page__field">
              Org Unit
              <select class="dashboard-page__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">All org units</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }

          <label class="dashboard-page__field">
            Turnover Risk Top N
            <input class="dashboard-page__select" type="number" [ngModel]="turnoverRiskTopN()" (ngModelChange)="onTurnoverTopNChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Credential Renewal Days Ahead
            <input class="dashboard-page__select" type="number" [ngModel]="credentialRenewalDaysAhead()" (ngModelChange)="onCredentialDaysAheadChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Payroll Anomaly Threshold %
            <input class="dashboard-page__select" type="number" [ngModel]="payrollAnomalyThresholdPercent()" (ngModelChange)="onAnomalyThresholdChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Payroll Anomaly Trailing Run Count
            <input class="dashboard-page__select" type="number" [ngModel]="payrollAnomalyTrailingRunCount()" (ngModelChange)="onAnomalyTrailingCountChange($event)" />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">Loading...</p>
        } @else if (summary(); as s) {
          <p class="dashboard-page__kpi-label">As of {{ s.asOf }}</p>

          <div class="dashboard-page__ai-summary">
            <gl-button variant="secondary" [loading]="generatingNarrative()" (pressed)="generateNarrative()">
              Generate AI Current-State Summary
            </gl-button>

            @if (narrative(); as text) {
              <p class="dashboard-page__ai-summary-text">
                <strong>Current-state snapshot, not a forecast:</strong>
                {{ text }}
              </p>
            }
          </div>

          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Credential Renewal Risk</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="s.credentialRenewalRiskCount > 0">
                {{ s.credentialRenewalRiskCount }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Training Gap</span>
              <span class="dashboard-page__kpi-value">{{ s.trainingGapPercent === null ? '—' : (s.trainingGapPercent | number: '1.1-1') + '%' }}</span>
            </div>
          </div>

          <h2 class="dashboard-page__section-title">Turnover Risk</h2>
          @if (turnoverRiskSorted().length === 0) {
            <p class="dashboard-page__empty">No turnover risk data.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Employee</th>
                    <th>Org Unit</th>
                    <th>Tenure (months)</th>
                    <th>Recent Absence Days</th>
                    <th>Risk Score</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of turnoverRiskSorted(); track row.employeeId) {
                    <tr>
                      <td>{{ row.employeeNumber }} — {{ row.employeeName }}</td>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.tenureMonths }}</td>
                      <td>{{ row.recentAbsenceDays }}</td>
                      <td [class.dashboard-page__cell--danger]="row.riskScore >= 70">{{ row.riskScore }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">Understaffing Risk</h2>
          @if (s.understaffingRisk.length === 0) {
            <p class="dashboard-page__empty">No understaffing risk data.</p>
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
                  @for (row of s.understaffingRisk; track row.orgUnitId + row.jobId) {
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

          <h2 class="dashboard-page__section-title">Payroll Anomalies</h2>
          @if (s.payrollAnomalies.length === 0) {
            <p class="dashboard-page__empty">No payroll anomalies detected.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Cost Center</th>
                    <th>Latest Run</th>
                    <th>Latest Total</th>
                    <th>Trailing Average</th>
                    <th>Deviation</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of s.payrollAnomalies; track row.costCenterId ?? row.costCenterName) {
                    <tr>
                      <td>{{ row.costCenterName }}</td>
                      <td>{{ row.latestPayrollRunNumber }}</td>
                      <td>{{ row.latestTotal | number: '1.0-2' }}</td>
                      <td>{{ row.trailingAverage | number: '1.0-2' }}</td>
                      <td class="dashboard-page__cell--danger">{{ row.deviationPercent | number: '1.1-1' }}%</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          @if (s.deferredCapabilities.length > 0) {
            <div class="dashboard-page__note">
              <strong>Not implemented yet</strong>
              @for (capability of s.deferredCapabilities; track capability) {
                <span>{{ capability }}</span>
              }
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">Failed to load predictive analytics summary.</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class PredictiveAnalyticsPage {
  private readonly analyticsService = inject(PredictiveAnalyticsService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly turnoverRiskTopN = signal(20);
  protected readonly credentialRenewalDaysAhead = signal(90);
  protected readonly payrollAnomalyThresholdPercent = signal(20);
  protected readonly payrollAnomalyTrailingRunCount = signal(6);
  protected readonly summary = signal<PredictiveAnalyticsSummary | null>(null);
  protected readonly loading = signal(false);
  protected readonly narrative = signal<string | null>(null);
  protected readonly generatingNarrative = signal(false);

  protected readonly turnoverRiskSorted = computed(() => [...(this.summary()?.turnoverRisk ?? [])].sort((a, b) => b.riskScore - a.riskScore));

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.orgUnitId.set(null);
    this.orgUnits.set([]);

    if (value) {
      this.orgUnitService.list(value, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }

    this.load();
  }

  protected onOrgUnitChange(value: string | null): void {
    this.orgUnitId.set(value);
    this.load();
  }

  protected onTurnoverTopNChange(value: number): void {
    this.turnoverRiskTopN.set(value || 20);
    this.load();
  }

  protected onCredentialDaysAheadChange(value: number): void {
    this.credentialRenewalDaysAhead.set(value || 90);
    this.load();
  }

  protected onAnomalyThresholdChange(value: number): void {
    this.payrollAnomalyThresholdPercent.set(value || 20);
    this.load();
  }

  protected onAnomalyTrailingCountChange(value: number): void {
    this.payrollAnomalyTrailingRunCount.set(value || 6);
    this.load();
  }

  protected generateNarrative(): void {
    this.generatingNarrative.set(true);

    this.analyticsService
      .getSummaryNarrative(
        this.facilityId(),
        this.orgUnitId(),
        this.turnoverRiskTopN(),
        this.credentialRenewalDaysAhead(),
        this.payrollAnomalyThresholdPercent(),
        this.payrollAnomalyTrailingRunCount(),
      )
      .subscribe({
        next: (result) => {
          this.narrative.set(result.summary);
          this.generatingNarrative.set(false);
        },
        error: () => {
          this.toastService.error('Failed to generate AI current-state summary.');
          this.generatingNarrative.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);
    this.narrative.set(null);

    this.analyticsService
      .getSummary(
        this.facilityId(),
        this.orgUnitId(),
        this.turnoverRiskTopN(),
        this.credentialRenewalDaysAhead(),
        this.payrollAnomalyThresholdPercent(),
        this.payrollAnomalyTrailingRunCount(),
      )
      .subscribe({
        next: (summary) => {
          this.summary.set(summary);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error('Failed to load predictive analytics summary.');
          this.loading.set(false);
        },
      });
  }
}
