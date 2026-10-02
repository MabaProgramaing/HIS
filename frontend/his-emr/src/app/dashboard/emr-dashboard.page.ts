import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { translateLabel } from '../shared/i18n.util';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  PageHeaderComponent,
  PermissionService,
  SimpleChartComponent,
  SimpleChartDatum,
  SkeletonComponent,
  ToastService,
} from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { EmrDashboard, EncounterTrendPoint, EmrDashboardService } from './emr-dashboard.service';

interface DashboardMetric {
  label: string;
  hint: string;
  value: number;
  route: string | null;
  permission: string;
  attention: boolean;
}

/**
 * Screen 01 -- the clinical dashboard. Every tile is the size of a worklist the user can open, and
 * tiles the user has no permission to act on are not shown at all, so a nurse and a physician each
 * see the work that is actually theirs (spec §12, §33).
 *
 * Grouped into what needs a clinical decision now (safety), what is outstanding (documentation and
 * requests), and what the department looks like today.
 */
@Component({
  selector: 'his-emr-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    AppShellLayoutComponent,
    ButtonComponent,
    PageHeaderComponent,
    SimpleChartComponent,
    SkeletonComponent,
    RouterLink,
    EmrNavComponent,
    SectionCardComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="emr-dashboard">
        <gl-page-header icon="pi-home" [title]="'emr.s.clinicalDashboard' | translate" [subtitle]="'emr.s.homeSubtitle' | translate">
          <div gl-page-header-actions class="emr-dashboard__actions">
            <gl-button variant="secondary" routerLink="/patients">{{ 'emr.s.patientSearch' | translate }}</gl-button>
            <gl-button routerLink="/new-visit">{{ 'emr.nav.newVisit' | translate }}</gl-button>
          </div>
        </gl-page-header>

        @if (loading()) {
          <gl-skeleton />
        } @else if (dashboard()) {
          @if (needsAttention().length > 0) {
            <his-emr-section icon="pi-exclamation-circle" [heading]="'emr.s.needsAttentionNow' | translate">
              <div class="emr-dashboard__stats">
                @for (metric of needsAttention(); track metric.label) {
                  <button
                    type="button"
                    class="emr-dashboard__stat"
                    [class.emr-dashboard__stat--attention]="metric.attention"
                    [disabled]="!metric.route"
                    (click)="open(metric)"
                  >
                    <span class="emr-dashboard__stat-value">{{ metric.value }}</span>
                    <span class="emr-dashboard__stat-label">{{ metric.label }}</span>
                    <span class="emr-dashboard__stat-hint">{{ metric.hint }}</span>
                  </button>
                }
              </div>
            </his-emr-section>
          }

          @if (outstandingWork().length > 0) {
            <his-emr-section icon="pi-list-check" [heading]="'emr.s.outstandingClinicalWork' | translate">
              <div class="emr-dashboard__stats">
                @for (metric of outstandingWork(); track metric.label) {
                  <button
                    type="button"
                    class="emr-dashboard__stat"
                    [class.emr-dashboard__stat--attention]="metric.attention"
                    [disabled]="!metric.route"
                    (click)="open(metric)"
                  >
                    <span class="emr-dashboard__stat-value">{{ metric.value }}</span>
                    <span class="emr-dashboard__stat-label">{{ metric.label }}</span>
                    <span class="emr-dashboard__stat-hint">{{ metric.hint }}</span>
                  </button>
                }
              </div>
            </his-emr-section>
          }

          <his-emr-section icon="pi-building" [heading]="'emr.s.departmentToday' | translate">
            <div class="emr-dashboard__stats">
              @for (metric of departmentToday(); track metric.label) {
                <button
                  type="button"
                  class="emr-dashboard__stat"
                  [disabled]="!metric.route"
                  (click)="open(metric)"
                >
                  <span class="emr-dashboard__stat-value">{{ metric.value }}</span>
                  <span class="emr-dashboard__stat-label">{{ metric.label }}</span>
                  <span class="emr-dashboard__stat-hint">{{ metric.hint }}</span>
                </button>
              }
            </div>
          </his-emr-section>
        }

        <his-emr-section icon="pi-chart-bar" [heading]="'emr.s.encountersLast14Days' | translate">
          @if (loadingTrend()) {
            <gl-skeleton />
          } @else if (trendData().length === 0) {
            <p class="emr-dashboard__empty">{{ 'emr.s.noEncountersInThisPeriod' | translate }}</p>
          } @else {
            <div class="emr-dashboard__chart">
              <gl-simple-chart type="line" [data]="trendData()" [label]="'emr.s.encounters' | translate" ariaLabel="Encounters per day trend chart" />
            </div>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class EmrDashboardPage {
  private readonly dashboardService = inject(EmrDashboardService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly dashboard = signal<EmrDashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly trendPoints = signal<EncounterTrendPoint[]>([]);
  protected readonly loadingTrend = signal(true);

  protected readonly trendData = computed<SimpleChartDatum[]>(() =>
    this.trendPoints().map((point) => ({ label: point.date.slice(5), value: point.count })),
  );

  protected readonly needsAttention = computed(() =>
    this.visible([
      {
        label: 'Critical results awaiting acknowledgement',
        hint: 'Open the worklist to acknowledge them',
        value: this.dashboard()?.unacknowledgedCriticalLabs ?? 0,
        route: '/critical-labs',
        permission: 'emr:lab-results:read',
        attention: (this.dashboard()?.unacknowledgedCriticalLabs ?? 0) > 0,
      },
      {
        label: 'Active clinical alerts',
        hint: 'Open the worklist to respond to them',
        value: this.dashboard()?.activeClinicalAlerts ?? 0,
        route: '/active-alerts',
        permission: 'emr:alerts:read',
        attention: (this.dashboard()?.activeClinicalAlerts ?? 0) > 0,
      },
      {
        label: 'Medications overdue',
        hint: 'Doses past their scheduled time',
        value: this.dashboard()?.medicationsOverdue ?? 0,
        route: '/medications-due',
        permission: 'emr:mar:read',
        attention: (this.dashboard()?.medicationsOverdue ?? 0) > 0,
      },
      {
        label: 'Medications due within the hour',
        hint: 'The next medication round',
        value: this.dashboard()?.medicationsDue ?? 0,
        route: '/medications-due',
        permission: 'emr:mar:read',
        attention: false,
      },
    ]),
  );

  protected readonly outstandingWork = computed(() =>
    this.visible([
      {
        label: 'Unsigned notes',
        hint: 'Documentation written but not signed',
        value: this.dashboard()?.unsignedNotes ?? 0,
        route: '/unsigned-notes',
        permission: 'emr:clinical-notes:read',
        attention: false,
      },
      {
        label: 'Pending consultations',
        hint: 'Clinical questions awaiting an answer',
        value: this.dashboard()?.pendingConsultations ?? 0,
        route: '/pending-consultations',
        permission: 'emr:consultations:read',
        attention: false,
      },
      {
        label: 'Pending referrals',
        hint: 'Open the worklist to decide on them',
        value: this.dashboard()?.pendingReferrals ?? 0,
        route: '/pending-referrals',
        permission: 'emr:referrals:read',
        attention: false,
      },
      {
        label: 'Draft discharge summaries',
        hint: 'Started but never finalised',
        value: this.dashboard()?.draftDischargeSummaries ?? 0,
        route: '/draft-discharge-summaries',
        permission: 'emr:discharge:read',
        attention: false,
      },
    ]),
  );

  protected readonly departmentToday = computed(() =>
    this.visible([
      {
        label: 'Current inpatients',
        hint: 'Open the ward board',
        value: this.dashboard()?.currentInpatients ?? 0,
        route: '/ward-board',
        permission: 'emr:adt:read',
        attention: false,
      },
      {
        label: 'Encounters in progress',
        hint: 'Open the board to see who is in the house',
        value: this.dashboard()?.encountersInProgress ?? 0,
        route: '/open-encounters',
        permission: 'emr:encounters:read',
        attention: false,
      },
      {
        label: 'Encounters started today',
        hint: 'Since midnight (UTC)',
        value: this.dashboard()?.encountersStartedToday ?? 0,
        route: '/open-encounters',
        permission: 'emr:encounters:read',
        attention: false,
      },
      {
        label: 'Active patients',
        hint: 'Registered and currently active',
        value: this.dashboard()?.totalActivePatients ?? 0,
        route: '/patients',
        permission: 'emr:patients:read',
        attention: false,
      },
    ]),
  );

  constructor() {
    this.dashboardService.get().subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the clinical dashboard.');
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

  protected open(metric: DashboardMetric): void {
    if (metric.route) {
      this.router.navigate([metric.route]);
    }
  }

  private readonly translate = inject(TranslateService);

  private visible(metrics: DashboardMetric[]): DashboardMetric[] {
    this.translate.currentLang();

    return metrics
      .filter((metric) => this.permissionService.hasPermission(metric.permission))
      .map((metric) => ({
        ...metric,
        label: translateLabel(this.translate, 'emr.s', metric.label),
        hint: translateLabel(this.translate, 'emr.s', metric.hint),
      }));
  }
}
