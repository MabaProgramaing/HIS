import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'predictiveAnalytics.title' | translate }}</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'common.facility' | translate }}
            <select class="dashboard-page__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">{{ 'predictiveAnalytics.filters.allFacilities' | translate }}</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          @if (facilityId()) {
            <label class="dashboard-page__field">
              {{ 'predictiveAnalytics.filters.orgUnit' | translate }}
              <select class="dashboard-page__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">{{ 'predictiveAnalytics.filters.allOrgUnits' | translate }}</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }

          <label class="dashboard-page__field">
            {{ 'predictiveAnalytics.filters.turnoverRiskTopN' | translate }}
            <input class="dashboard-page__select" type="number" [ngModel]="turnoverRiskTopN()" (ngModelChange)="onTurnoverTopNChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'predictiveAnalytics.filters.credentialRenewalDaysAhead' | translate }}
            <input
              class="dashboard-page__select"
              type="number"
              [ngModel]="credentialRenewalDaysAhead()"
              (ngModelChange)="onCredentialDaysAheadChange($event)"
            />
          </label>

          <label class="dashboard-page__field">
            {{ 'predictiveAnalytics.filters.payrollAnomalyThresholdPercent' | translate }}
            <input
              class="dashboard-page__select"
              type="number"
              [ngModel]="payrollAnomalyThresholdPercent()"
              (ngModelChange)="onAnomalyThresholdChange($event)"
            />
          </label>

          <label class="dashboard-page__field">
            {{ 'predictiveAnalytics.filters.payrollAnomalyTrailingRunCount' | translate }}
            <input
              class="dashboard-page__select"
              type="number"
              [ngModel]="payrollAnomalyTrailingRunCount()"
              (ngModelChange)="onAnomalyTrailingCountChange($event)"
            />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'predictiveAnalytics.loading' | translate }}</p>
        } @else if (summary(); as s) {
          <p class="dashboard-page__kpi-label">{{ translate.instant('predictiveAnalytics.asOf', { date: s.asOf }) }}</p>

          <div class="dashboard-page__ai-summary">
            <gl-button variant="secondary" [loading]="generatingNarrative()" (pressed)="generateNarrative()">
              {{ 'predictiveAnalytics.generateNarrative' | translate }}
            </gl-button>

            @if (narrative(); as text) {
              <p class="dashboard-page__ai-summary-text">
                <strong>{{ 'predictiveAnalytics.narrativeDisclaimer' | translate }}</strong>
                {{ text }}
              </p>
            }
          </div>

          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'predictiveAnalytics.kpis.credentialRenewalRisk' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="s.credentialRenewalRiskCount > 0">
                {{ s.credentialRenewalRiskCount }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'predictiveAnalytics.kpis.trainingGap' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ s.trainingGapPercent === null ? '—' : (s.trainingGapPercent | number: '1.1-1') + '%' }}</span>
            </div>
          </div>

          <h2 class="dashboard-page__section-title">{{ 'predictiveAnalytics.sections.turnoverRisk' | translate }}</h2>
          @if (turnoverRiskSorted().length === 0) {
            <p class="dashboard-page__empty">{{ 'predictiveAnalytics.empty.turnoverRisk' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'predictiveAnalytics.columns.employee' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.orgUnit' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.tenureMonths' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.recentAbsenceDays' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.riskScore' | translate }}</th>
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

          <h2 class="dashboard-page__section-title">{{ 'predictiveAnalytics.sections.understaffingRisk' | translate }}</h2>
          @if (s.understaffingRisk.length === 0) {
            <p class="dashboard-page__empty">{{ 'predictiveAnalytics.empty.understaffingRisk' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'predictiveAnalytics.columns.orgUnit' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.job' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.metricType' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.required' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.current' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.gap' | translate }}</th>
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

          <h2 class="dashboard-page__section-title">{{ 'predictiveAnalytics.sections.payrollAnomalies' | translate }}</h2>
          @if (s.payrollAnomalies.length === 0) {
            <p class="dashboard-page__empty">{{ 'predictiveAnalytics.empty.payrollAnomalies' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'predictiveAnalytics.columns.costCenter' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.latestRun' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.latestTotal' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.trailingAverage' | translate }}</th>
                    <th>{{ 'predictiveAnalytics.columns.deviation' | translate }}</th>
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
              <strong>{{ 'predictiveAnalytics.deferredCapabilities' | translate }}</strong>
              @for (capability of s.deferredCapabilities; track capability) {
                <span>{{ capability }}</span>
              }
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">{{ 'predictiveAnalytics.toast.loadFailed' | translate }}</p>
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
  protected readonly translate = inject(TranslateService);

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
          this.toastService.error(this.translate.instant('predictiveAnalytics.toast.narrativeFailed'));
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
          this.toastService.error(this.translate.instant('predictiveAnalytics.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
