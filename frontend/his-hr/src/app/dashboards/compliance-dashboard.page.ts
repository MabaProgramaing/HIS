import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { ComplianceDashboard } from './dashboard.models';
import { DashboardsService } from './dashboards.service';

@Component({
  selector: 'his-hr-compliance-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'dashboards.compliance.title' | translate }}</h1>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'dashboards.common.loading' | translate }}</p>
        } @else if (dashboard(); as d) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.compliance.kpis.credentialCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.credentialCompliancePercent === null ? '—' : (d.credentialCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.compliance.kpis.licenseExpirations90d' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="d.licenseExpirationsNext90Days > 0">
                {{ d.licenseExpirationsNext90Days }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.compliance.kpis.trainingCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.trainingCompliancePercent === null ? '—' : (d.trainingCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.compliance.kpis.vaccinationCompliance' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ d.vaccinationCompliancePercent === null ? '—' : (d.vaccinationCompliancePercent | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'dashboards.compliance.kpis.contractExpirations90d' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="d.contractExpirationsNext90Days > 0">
                {{ d.contractExpirationsNext90Days }}
              </span>
            </div>
          </div>
        } @else {
          <p class="dashboard-page__empty">{{ 'dashboards.compliance.toast.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class ComplianceDashboardPage {
  private readonly dashboardsService = inject(DashboardsService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly dashboard = signal<ComplianceDashboard | null>(null);
  protected readonly loading = signal(false);

  constructor() {
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.dashboardsService.getCompliance().subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('dashboards.compliance.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
