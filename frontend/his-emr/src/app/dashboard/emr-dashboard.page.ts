import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, SimpleChartComponent, SimpleChartDatum, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { EmrDashboard, EncounterTrendPoint, EmrDashboardService } from './emr-dashboard.service';

/** Cross-patient operational counts: today's workload plus the open safety follow-ups. */
@Component({
  selector: 'his-emr-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, SimpleChartComponent, SkeletonComponent, RouterLink, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="emr-dashboard">
        <header class="emr-dashboard__header">
          <h1>EMR Dashboard</h1>
          <gl-button routerLink="/patients">Open Patients</gl-button>
        </header>

        @if (loading()) {
          <gl-skeleton />
        } @else if (dashboard(); as d) {
          <div class="emr-dashboard__stats">
            <section class="emr-dashboard__stat">
              <span class="emr-dashboard__stat-value">{{ d.totalActivePatients }}</span>
              <span class="emr-dashboard__stat-label">Active Patients</span>
              <span class="emr-dashboard__stat-hint">Registered and currently active</span>
            </section>

            <section class="emr-dashboard__stat emr-dashboard__stat--link" routerLink="/open-encounters">
              <span class="emr-dashboard__stat-value">{{ d.encountersInProgress }}</span>
              <span class="emr-dashboard__stat-label">Encounters In Progress</span>
              <span class="emr-dashboard__stat-hint">Open the board to see who is in the house</span>
            </section>

            <section class="emr-dashboard__stat">
              <span class="emr-dashboard__stat-value">{{ d.encountersStartedToday }}</span>
              <span class="emr-dashboard__stat-label">Encounters Today</span>
              <span class="emr-dashboard__stat-hint">Started since midnight (UTC)</span>
            </section>

            <section
              class="emr-dashboard__stat emr-dashboard__stat--link"
              [class.emr-dashboard__stat--attention]="d.unacknowledgedCriticalLabs > 0"
              routerLink="/critical-labs"
            >
              <span class="emr-dashboard__stat-value">{{ d.unacknowledgedCriticalLabs }}</span>
              <span class="emr-dashboard__stat-label">Critical Labs Awaiting Acknowledgement</span>
              <span class="emr-dashboard__stat-hint">Open the worklist to acknowledge them</span>
            </section>

            <section
              class="emr-dashboard__stat emr-dashboard__stat--link"
              [class.emr-dashboard__stat--attention]="d.activeClinicalAlerts > 0"
              routerLink="/active-alerts"
            >
              <span class="emr-dashboard__stat-value">{{ d.activeClinicalAlerts }}</span>
              <span class="emr-dashboard__stat-label">Active Clinical Alerts</span>
              <span class="emr-dashboard__stat-hint">Open the worklist to respond to them</span>
            </section>

            <section class="emr-dashboard__stat emr-dashboard__stat--link" routerLink="/pending-referrals">
              <span class="emr-dashboard__stat-value">{{ d.pendingReferrals }}</span>
              <span class="emr-dashboard__stat-label">Pending Referrals</span>
              <span class="emr-dashboard__stat-hint">Open the worklist to decide on them</span>
            </section>
          </div>
        }

        <section class="emr-dashboard__trend">
          <h2 class="emr-dashboard__trend-title">Encounters — last 14 days</h2>
          @if (loadingTrend()) {
            <gl-skeleton />
          } @else if (trendData().length === 0) {
            <p class="emr-dashboard__empty">No encounters in this period.</p>
          } @else {
            <div class="emr-dashboard__chart">
              <gl-simple-chart type="line" [data]="trendData()" label="Encounters" ariaLabel="Encounters per day trend chart" />
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class EmrDashboardPage {
  private readonly dashboardService = inject(EmrDashboardService);
  private readonly toastService = inject(ToastService);

  protected readonly dashboard = signal<EmrDashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly trendPoints = signal<EncounterTrendPoint[]>([]);
  protected readonly loadingTrend = signal(true);

  protected readonly trendData = computed<SimpleChartDatum[]>(() =>
    this.trendPoints().map((point) => ({ label: point.date.slice(5), value: point.count })),
  );

  constructor() {
    this.dashboardService.get().subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the EMR dashboard.');
        this.loading.set(false);
      },
    });

    this.dashboardService.getEncounterTrend().subscribe({
      next: (trend) => {
        this.trendPoints.set(trend.points);
        this.loadingTrend.set(false);
      },
      error: () => {
        this.loadingTrend.set(false);
      },
    });
  }
}
