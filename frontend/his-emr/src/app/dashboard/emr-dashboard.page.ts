import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { translateLabel } from '../shared/i18n.util';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { DecimalPipe } from '@angular/common';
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
import { EmrDashboard, EncounterTrendPoint, EmrDashboardService } from './emr-dashboard.service';

interface DashboardMetric {
  /** Stable identity for @for tracking; the label changes with the language. */
  key: string;
  icon: string;
  tone: 'blue' | 'green' | 'violet' | 'amber';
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
  imports: [
    TranslatePipe,
    DecimalPipe,
    AppShellLayoutComponent,
    ButtonComponent,
    PageHeaderComponent,
    SimpleChartComponent,
    SkeletonComponent,
    RouterLink,
    EmrNavComponent,
  ],
  styleUrl: './emr-dashboard.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="dash">
        <gl-page-header icon="pi-home" [title]="'emr.s.clinicalDashboard' | translate" [subtitle]="'emr.s.homeSubtitle' | translate">
          <div gl-page-header-actions class="dash__actions">
            <gl-button variant="secondary" routerLink="/patients">{{ 'emr.s.patientSearch' | translate }}</gl-button>
            <gl-button routerLink="/new-visit">{{ 'emr.nav.newVisit' | translate }}</gl-button>
          </div>
        </gl-page-header>

        @if (loading()) {
          <gl-skeleton />
        } @else if (dashboard()) {
          <!-- The department at a glance: four headline numbers. -->
          @if (departmentToday().length > 0) {
            <section class="dash__kpis" [attr.aria-label]="'emr.s.departmentToday' | translate">
              @for (metric of departmentToday(); track metric.key) {
                <button type="button" class="dash-kpi pf-card" [disabled]="!metric.route" (click)="open(metric)">
                  <span class="dash-kpi__icon" [class]="'dash-kpi__icon dash-kpi__icon--' + metric.tone" aria-hidden="true">
                    <i class="pi" [class]="'pi ' + metric.icon"></i>
                  </span>
                  <span class="dash-kpi__body">
                    <span class="dash-kpi__value">{{ metric.value | number }}</span>
                    <span class="dash-kpi__label">{{ metric.label }}</span>
                    <span class="dash-kpi__hint">{{ metric.hint }}</span>
                  </span>
                  <i class="pi pi-chevron-right dash__chevron" aria-hidden="true"></i>
                </button>
              }
            </section>
          }

          <div class="dash__grid">
            <div class="dash__main">
              @if (needsAttention().length > 0) {
                <section class="pf-card dash__card">
                  <header class="dash__card-head">
                    <span class="pf-badge pf-badge--sm dash__badge--danger" aria-hidden="true"><i class="pi pi-exclamation-circle"></i></span>
                    <h2>{{ 'emr.s.needsAttentionNow' | translate }}</h2>
                    @if (attentionTotal() > 0) {
                      <span class="dash__count dash__count--danger">{{ attentionTotal() }}</span>
                    }
                  </header>
                  <div class="dash__alerts">
                    @for (metric of needsAttention(); track metric.key) {
                      <button
                        type="button"
                        class="dash-alert"
                        [class.dash-alert--hot]="metric.attention"
                        [disabled]="!metric.route"
                        (click)="open(metric)"
                      >
                        <span class="dash-alert__icon" aria-hidden="true"><i class="pi" [class]="'pi ' + metric.icon"></i></span>
                        <span class="dash-alert__text">
                          <span class="dash-alert__label">{{ metric.label }}</span>
                          <span class="dash-alert__hint">{{ metric.hint }}</span>
                        </span>
                        <span class="dash-alert__value">{{ metric.value }}</span>
                      </button>
                    }
                  </div>
                </section>
              }

              <section class="pf-card dash__card">
                <header class="dash__card-head">
                  <span class="pf-badge pf-badge--sm" aria-hidden="true"><i class="pi pi-chart-line"></i></span>
                  <h2>{{ 'emr.s.encountersLast14Days' | translate }}</h2>
                  @if (trendTotal() > 0) {
                    <span class="dash__count">{{ trendTotal() | number }}</span>
                  }
                </header>
                @if (loadingTrend()) {
                  <gl-skeleton />
                } @else if (trendData().length === 0) {
                  <p class="dash__empty">{{ 'emr.s.noEncountersInThisPeriod' | translate }}</p>
                } @else {
                  <div class="dash__chart" dir="ltr">
                    <gl-simple-chart
                      type="bar"
                      color="#76c0ec"
                      [data]="trendData()"
                      [label]="'emr.s.encounters' | translate"
                      [ariaLabel]="'emr.s.encountersLast14Days' | translate"
                    />
                  </div>
                }
              </section>
            </div>

            @if (outstandingWork().length > 0) {
              <aside class="pf-card dash__card dash__side">
                <header class="dash__card-head">
                  <span class="pf-badge pf-badge--sm" aria-hidden="true"><i class="pi pi-list-check"></i></span>
                  <h2>{{ 'emr.s.outstandingClinicalWork' | translate }}</h2>
                </header>
                <ul class="dash__list" role="list">
                  @for (metric of outstandingWork(); track metric.key) {
                    <li>
                      <button type="button" class="dash-row" [disabled]="!metric.route" (click)="open(metric)">
                        <span class="dash-row__icon" aria-hidden="true"><i class="pi" [class]="'pi ' + metric.icon"></i></span>
                        <span class="dash-row__text">
                          <span class="dash-row__label">{{ metric.label }}</span>
                          <span class="dash-row__hint">{{ metric.hint }}</span>
                        </span>
                        <span class="dash-row__value" [class.dash-row__value--zero]="metric.value === 0">{{ metric.value }}</span>
                        <i class="pi pi-chevron-right dash__chevron" aria-hidden="true"></i>
                      </button>
                    </li>
                  }
                </ul>
              </aside>
            }
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class EmrDashboardPage {
  private readonly dashboardService = inject(EmrDashboardService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly dashboard = signal<EmrDashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly trendPoints = signal<EncounterTrendPoint[]>([]);
  protected readonly loadingTrend = signal(true);

  /** "3/10" (day/month). Plain digits: the chart canvas has no bidi handling for Arabic dates. */
  protected readonly trendData = computed<SimpleChartDatum[]>(() =>
    this.trendPoints().map((point) => {
      const [, month, day] = point.date.split('-').map(Number);
      return { label: `${day}/${month}`, value: point.count };
    }),
  );

  protected readonly trendTotal = computed(() => this.trendPoints().reduce((sum, point) => sum + point.count, 0));

  protected readonly attentionTotal = computed(() =>
    this.needsAttention()
      .filter((metric) => metric.attention)
      .reduce((sum, metric) => sum + metric.value, 0),
  );

  protected readonly needsAttention = computed(() =>
    this.visible([
      {
        key: 'critical-labs',
        icon: 'pi-flag',
        tone: 'amber',
        label: 'Critical results awaiting acknowledgement',
        hint: 'Open the worklist to acknowledge them',
        value: this.dashboard()?.unacknowledgedCriticalLabs ?? 0,
        route: '/critical-labs',
        permission: 'emr:lab-results:read',
        attention: (this.dashboard()?.unacknowledgedCriticalLabs ?? 0) > 0,
      },
      {
        key: 'alerts',
        icon: 'pi-bell',
        tone: 'amber',
        label: 'Active clinical alerts',
        hint: 'Open the worklist to respond to them',
        value: this.dashboard()?.activeClinicalAlerts ?? 0,
        route: '/active-alerts',
        permission: 'emr:alerts:read',
        attention: (this.dashboard()?.activeClinicalAlerts ?? 0) > 0,
      },
      {
        key: 'meds-overdue',
        icon: 'pi-clock',
        tone: 'amber',
        label: 'Medications overdue',
        hint: 'Doses past their scheduled time',
        value: this.dashboard()?.medicationsOverdue ?? 0,
        route: '/medications-due',
        permission: 'emr:mar:read',
        attention: (this.dashboard()?.medicationsOverdue ?? 0) > 0,
      },
      {
        key: 'meds-due',
        icon: 'gl-pi-pill',
        tone: 'blue',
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
        key: 'unsigned-notes',
        icon: 'pi-pen-to-square',
        tone: 'blue',
        label: 'Unsigned notes',
        hint: 'Documentation written but not signed',
        value: this.dashboard()?.unsignedNotes ?? 0,
        route: '/unsigned-notes',
        permission: 'emr:clinical-notes:read',
        attention: false,
      },
      {
        key: 'consultations',
        icon: 'pi-comments',
        tone: 'violet',
        label: 'Pending consultations',
        hint: 'Clinical questions awaiting an answer',
        value: this.dashboard()?.pendingConsultations ?? 0,
        route: '/pending-consultations',
        permission: 'emr:consultations:read',
        attention: false,
      },
      {
        key: 'referrals',
        icon: 'pi-send',
        tone: 'green',
        label: 'Pending referrals',
        hint: 'Open the worklist to decide on them',
        value: this.dashboard()?.pendingReferrals ?? 0,
        route: '/pending-referrals',
        permission: 'emr:referrals:read',
        attention: false,
      },
      {
        key: 'discharge-drafts',
        icon: 'pi-file-edit',
        tone: 'amber',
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
        key: 'inpatients',
        icon: 'pi-building',
        tone: 'blue',
        label: 'Current inpatients',
        hint: 'Open the ward board',
        value: this.dashboard()?.currentInpatients ?? 0,
        route: '/ward-board',
        permission: 'emr:adt:read',
        attention: false,
      },
      {
        key: 'in-progress',
        icon: 'pi-clipboard',
        tone: 'green',
        label: 'Encounters in progress',
        hint: 'Open the board to see who is in the house',
        value: this.dashboard()?.encountersInProgress ?? 0,
        route: '/open-encounters',
        permission: 'emr:encounters:read',
        attention: false,
      },
      {
        key: 'today',
        icon: 'pi-calendar-plus',
        tone: 'violet',
        label: 'Encounters started today',
        hint: 'Since midnight (UTC)',
        value: this.dashboard()?.encountersStartedToday ?? 0,
        route: '/open-encounters',
        permission: 'emr:encounters:read',
        attention: false,
      },
      {
        key: 'patients',
        icon: 'pi-users',
        tone: 'amber',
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
