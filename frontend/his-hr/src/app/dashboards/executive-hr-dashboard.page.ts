import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe, ButtonComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Executive HR Dashboard</h1>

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
              <span class="dashboard-page__kpi-label">Headcount</span>
              <span class="dashboard-page__kpi-value">{{ d.headcount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">FTE</span>
              <span class="dashboard-page__kpi-value">{{ d.fte | number: '1.1-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Vacancy Rate</span>
              <span class="dashboard-page__kpi-value">{{ d.vacancyRatePercent === null ? '—' : (d.vacancyRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Turnover Rate</span>
              <span class="dashboard-page__kpi-value">{{ d.turnoverRatePercent === null ? '—' : (d.turnoverRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Retention Rate</span>
              <span class="dashboard-page__kpi-value">{{ d.retentionRatePercent === null ? '—' : (d.retentionRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Absenteeism Rate</span>
              <span class="dashboard-page__kpi-value">{{ d.absenteeismRatePercent === null ? '—' : (d.absenteeismRatePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime Hours</span>
              <span class="dashboard-page__kpi-value">{{ d.overtimeHours | number: '1.0-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime Cost</span>
              <span class="dashboard-page__kpi-value">{{ d.overtimeCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Labor Cost</span>
              <span class="dashboard-page__kpi-value">{{ d.laborCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Payroll Cost</span>
              <span class="dashboard-page__kpi-value">{{ d.payrollCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Open Requisitions</span>
              <span class="dashboard-page__kpi-value">{{ d.openRequisitionCount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Training Compliance</span>
              <span class="dashboard-page__kpi-value">{{ d.trainingCompliancePercent === null ? '—' : (d.trainingCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Avg. Performance Rating</span>
              <span class="dashboard-page__kpi-value">{{ d.averagePerformanceRating === null ? '—' : (d.averagePerformanceRating | number: '1.1-2') }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Credential Compliance</span>
              <span class="dashboard-page__kpi-value">{{ d.credentialCompliancePercent === null ? '—' : (d.credentialCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
          </div>

          <div class="dashboard-page__ai-summary">
            <gl-button variant="secondary" [loading]="aiSummaryLoading()" (pressed)="generateAiSummary()">Generate AI Summary</gl-button>

            @if (aiSummary(); as summary) {
              <p class="dashboard-page__ai-summary-text">{{ summary }}</p>
            }
          </div>
        } @else {
          <p class="dashboard-page__empty">Failed to load executive HR dashboard.</p>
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
        this.toastService.error('Failed to generate AI summary.');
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
        this.toastService.error('Failed to load executive HR dashboard.');
        this.loading.set(false);
      },
    });
  }
}
