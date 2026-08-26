import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { EmrDashboard, EmrDashboardService } from './emr-dashboard.service';

/** Cross-patient operational counts: today's workload plus the open safety follow-ups. */
@Component({
  selector: 'his-emr-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, SkeletonComponent, RouterLink, EmrNavComponent],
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

            <section class="emr-dashboard__stat">
              <span class="emr-dashboard__stat-value">{{ d.encountersInProgress }}</span>
              <span class="emr-dashboard__stat-label">Encounters In Progress</span>
              <span class="emr-dashboard__stat-hint">Open right now across all patients</span>
            </section>

            <section class="emr-dashboard__stat">
              <span class="emr-dashboard__stat-value">{{ d.encountersStartedToday }}</span>
              <span class="emr-dashboard__stat-label">Encounters Today</span>
              <span class="emr-dashboard__stat-hint">Started since midnight (UTC)</span>
            </section>

            <section class="emr-dashboard__stat" [class.emr-dashboard__stat--attention]="d.unacknowledgedCriticalLabs > 0">
              <span class="emr-dashboard__stat-value">{{ d.unacknowledgedCriticalLabs }}</span>
              <span class="emr-dashboard__stat-label">Critical Labs Awaiting Acknowledgement</span>
              <span class="emr-dashboard__stat-hint">Critical results not yet acknowledged</span>
            </section>

            <section class="emr-dashboard__stat" [class.emr-dashboard__stat--attention]="d.activeClinicalAlerts > 0">
              <span class="emr-dashboard__stat-value">{{ d.activeClinicalAlerts }}</span>
              <span class="emr-dashboard__stat-label">Active Clinical Alerts</span>
              <span class="emr-dashboard__stat-hint">Decision-support alerts awaiting a response</span>
            </section>

            <section class="emr-dashboard__stat">
              <span class="emr-dashboard__stat-value">{{ d.pendingReferrals }}</span>
              <span class="emr-dashboard__stat-label">Pending Referrals</span>
              <span class="emr-dashboard__stat-hint">Referred but not yet accepted</span>
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class EmrDashboardPage {
  private readonly dashboardService = inject(EmrDashboardService);
  private readonly toastService = inject(ToastService);

  protected readonly dashboard = signal<EmrDashboard | null>(null);
  protected readonly loading = signal(true);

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
  }
}
