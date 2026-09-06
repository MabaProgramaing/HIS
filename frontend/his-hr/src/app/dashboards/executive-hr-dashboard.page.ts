import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { ExecutiveHrDashboard } from './dashboard.models';
import { DashboardsService } from './dashboards.service';

function firstDayOfMonth(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-01`;
}

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-hr-executive-hr-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe, ButtonComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'dashboards.executive.title' | translate }}</h1>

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
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.headcount' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.headcount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.fte' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.fte | number: '1.1-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.vacancyRate' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.vacancyRatePercent === null ? '—' : (d.vacancyRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.turnoverRate' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.turnoverRatePercent === null ? '—' : (d.turnoverRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.retentionRate' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.retentionRatePercent === null ? '—' : (d.retentionRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.absenteeismRate' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.absenteeismRatePercent === null ? '—' : (d.absenteeismRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.overtimeHours' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.overtimeHours | number: '1.0-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.overtimeCost' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.overtimeCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.laborCost' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.laborCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.payrollCost' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.payrollCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.openRequisitions' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.openRequisitionCount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.trainingCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.trainingCompliancePercent === null ? '—' : (d.trainingCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.avgPerformanceRating' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.averagePerformanceRating === null ? '—' : (d.averagePerformanceRating | number: '1.1-2') }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.executive.kpis.credentialCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.credentialCompliancePercent === null ? '—' : (d.credentialCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
          </div>

          <div class="dashboard-page__ai-summary">
            <gl-button variant="secondary" [loading]="aiSummaryLoading()" (pressed)="generateAiSummary()">{{ 'dashboards.executive.generateAiSummary' | translate }}</gl-button>

            @if (aiSummary(); as summary) {
              <p class="dashboard-page__ai-summary-text">{{ summary }}</p>
            }
          </div>
        } @else {
          <p class="dashboard-page__empty">{{ 'dashboards.executive.toast.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class ExecutiveHrDashboardPage {
  private readonly dashboardsService = inject(DashboardsService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly periodStart = signal(firstDayOfMonth());
  protected readonly periodEnd = signal(today());
  protected readonly dashboard = signal<ExecutiveHrDashboard | null>(null);
  protected readonly loading = signal(false);
  protected readonly aiSummary = signal<string | null>(null);
  protected readonly aiSummaryLoading = signal(false);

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

  protected generateAiSummary(): void {
    this.aiSummaryLoading.set(true);

    this.dashboardsService.getExecutiveSummary(this.periodStart(), this.periodEnd(), this.facilityId()).subscribe({
      next: (result) => {
        this.aiSummary.set(result.summary);
        this.aiSummaryLoading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('dashboards.executive.toast.aiSummaryFailed'));
        this.aiSummaryLoading.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);
    this.aiSummary.set(null);

    this.dashboardsService.getExecutive(this.periodStart(), this.periodEnd(), this.facilityId()).subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('dashboards.executive.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
