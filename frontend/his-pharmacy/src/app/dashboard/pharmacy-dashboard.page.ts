import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { OperationalDashboard, SafetyDashboard } from '../analytics/analytics.models';
import { AnalyticsService } from '../analytics/analytics.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';

/**
 * The module landing page (spec §46.1, §46.2).
 *
 * Every tile is a count of work waiting, not a score for yesterday — a dashboard that reports how
 * well last month went does not tell anyone what to pick up. The figures come from the server rather
 * than being counted client-side out of list endpoints, because the queue is no longer small and a
 * capped read would quietly under-report it.
 */
@Component({
  selector: 'his-pharmacy-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, RouterLink, PharmacyNavComponent, ButtonModule, MessageModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="pharmacy-dashboard">
        <header class="pharmacy-dashboard__header">
          <div>
            <h1>{{ 'dashboard.title' | translate }}</h1>
            <p class="pharmacy-dashboard__subtitle">{{ 'dashboard.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (operational(); as operations) {
          <h2 class="pharmacy-dashboard__section">{{ 'dashboard.operational' | translate }}</h2>

          <div class="pharmacy-kpi-grid">
            <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-list-check" aria-hidden="true"></i></span>
                {{ 'dashboard.awaitingVerification' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.awaitingVerification }}</div>
              @if (operations.urgentAwaitingVerification > 0) {
                <div class="pharmacy-dashboard__meta">
                  {{ operations.urgentAwaitingVerification }} {{ 'dashboard.urgent' | translate }}
                  @if (operations.oldestUrgentWaitMinutes !== null) {
                    · {{ 'dashboard.oldestWaiting' | translate }} {{ operations.oldestUrgentWaitMinutes }}
                    {{ 'analytics.minutes' | translate }}
                  }
                </div>
              }
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-comments" aria-hidden="true"></i></span>
                {{ 'dashboard.clarificationsPending' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.clarificationsPending }}</div>
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
                {{ 'dashboard.readyForDelivery' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.readyForDelivery }}</div>
            </article>

            <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
                {{ 'dashboard.compoundingQueue' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.compoundingQueue }}</div>
              @if (operations.overdueCompounding > 0) {
                <div class="pharmacy-dashboard__meta">
                  {{ operations.overdueCompounding }} {{ 'compounding.overdue' | translate }}
                </div>
              }
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-check-square" aria-hidden="true"></i></span>
                {{ 'dashboard.awaitingCheck' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.preparationsAwaitingCheck }}</div>
            </article>

            <!-- A shortage says what cannot be given; this says what is about to be lost (spec §46.1). -->
            <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-clock" aria-hidden="true"></i></span>
                {{ 'dashboard.nearExpiryLots' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.nearExpiryLots }}</div>
              @if (operations.recalledLots > 0) {
                <div class="pharmacy-dashboard__meta">
                  {{ operations.recalledLots }} {{ 'dashboard.recalledLots' | translate }}
                </div>
              }
            </article>

            <article class="pharmacy-kpi-card pharmacy-kpi-card--danger">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
                {{ 'dashboard.shortages' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.activeShortages }}</div>
              @if (operations.criticalShortages > 0) {
                <div class="pharmacy-dashboard__meta">
                  {{ operations.criticalShortages }} {{ 'dashboard.critical' | translate }}
                </div>
              }
            </article>

            <article class="pharmacy-kpi-card pharmacy-kpi-card--danger">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-undo" aria-hidden="true"></i></span>
                {{ 'dashboard.recallFollowUps' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.openRecallFollowUps }}</div>
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">
                <span class="pharmacy-kpi-card__icon"><i class="pi pi-clone" aria-hidden="true"></i></span>
                {{ 'dashboard.partialFills' | translate }}
              </div>
              <div class="pharmacy-kpi-card__value">{{ operations.partiallyFilled }}</div>
            </article>
          </div>
        }

        @if (safety(); as safetyBoard) {
          <h2 class="pharmacy-dashboard__section">{{ 'dashboard.safety' | translate }}</h2>

          <div class="pharmacy-kpi-grid">
            <article class="pharmacy-kpi-card pharmacy-kpi-card--danger">
              <div class="pharmacy-kpi-card__label">{{ 'dashboard.overrides' | translate }}</div>
              <div class="pharmacy-kpi-card__value">
                {{ safetyBoard.highSeverityIssuesOverridden }} / {{ safetyBoard.highSeverityIssuesRaised }}
              </div>
            </article>

            <article class="pharmacy-kpi-card pharmacy-kpi-card--success">
              <div class="pharmacy-kpi-card__label">{{ 'interventions.acceptanceRate' | translate }}</div>
              <div class="pharmacy-kpi-card__value">
                @if (safetyBoard.interventionAcceptanceRate !== null) {
                  {{ safetyBoard.interventionAcceptanceRate }}%
                } @else {
                  —
                }
              </div>
              <div class="pharmacy-dashboard__meta">
                {{ safetyBoard.interventionsRaised }} {{ 'dashboard.raised' | translate }}
              </div>
            </article>

            <article class="pharmacy-kpi-card pharmacy-kpi-card--danger">
              <div class="pharmacy-kpi-card__label">{{ 'dashboard.controlledDiscrepancies' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ safetyBoard.openControlledDiscrepancies }}</div>
              @if (safetyBoard.escalatedControlledDiscrepancies > 0) {
                <div class="pharmacy-dashboard__meta">
                  {{ safetyBoard.escalatedControlledDiscrepancies }} {{ 'dashboard.escalated' | translate }}
                </div>
              }
            </article>

            <article class="pharmacy-kpi-card pharmacy-kpi-card--warning">
              <div class="pharmacy-kpi-card__label">{{ 'dashboard.criticalClarifications' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ safetyBoard.criticalClarificationsPending }}</div>
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'dashboard.highAlertDispenses' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ safetyBoard.highAlertDispenses }}</div>
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'dashboard.stewardship' | translate }}</div>
              <div class="pharmacy-kpi-card__value">{{ safetyBoard.stewardshipInterventions }}</div>
            </article>

            <article class="pharmacy-kpi-card">
              <div class="pharmacy-kpi-card__label">{{ 'dashboard.reconciliation' | translate }}</div>
              <div class="pharmacy-kpi-card__value">
                {{ safetyBoard.reconciliationCompletionRate !== null ? safetyBoard.reconciliationCompletionRate + '%' : '—' }}
              </div>
              <div class="pharmacy-dashboard__meta">
                {{ safetyBoard.reconciliationsCompleted }} / {{ safetyBoard.reconciliationsCompleted + safetyBoard.reconciliationsOutstanding }}
                @if (safetyBoard.reconciliationDiscrepanciesOpen > 0) {
                  · {{ safetyBoard.reconciliationDiscrepanciesOpen }} {{ 'dashboard.awaitingPrescriber' | translate }}
                }
              </div>
            </article>
          </div>

          @if (safetyBoard.degradedDecisionSupportVerifications > 0) {
            <p-message severity="warn" [closable]="false">
              {{ 'dashboard.degradedDecisionSupport' | translate }}:
              {{ safetyBoard.degradedDecisionSupportVerifications }}
            </p-message>
          }
        }

        <section class="pharmacy-dashboard__links">
          <h2>{{ 'dashboard.quickLinks' | translate }}</h2>
          <div class="pharmacy-dashboard__link-row">
            <p-button [text]="true" icon="pi pi-list-check" [label]="'nav.queue' | translate" routerLink="/queue" />
            <p-button [text]="true" icon="pi pi-percentage" [label]="'nav.compounding' | translate" routerLink="/compounding" />
            <p-button [text]="true" icon="pi pi-exclamation-triangle" [label]="'nav.shortages' | translate" routerLink="/shortages" />
            <p-button [text]="true" icon="pi pi-undo" [label]="'nav.recalls' | translate" routerLink="/recalls" />
            <p-button [text]="true" icon="pi pi-chart-bar" [label]="'nav.analytics' | translate" routerLink="/analytics" />
            <p-button [text]="true" icon="pi pi-book" [label]="'nav.medications' | translate" routerLink="/medications" />
          </div>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './pharmacy-dashboard.page.scss',
})
export class PharmacyDashboardPage {
  private readonly analyticsService = inject(AnalyticsService);

  protected readonly operational = signal<OperationalDashboard | null>(null);
  protected readonly safety = signal<SafetyDashboard | null>(null);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.analyticsService.operational().subscribe({
      next: (dashboard) => this.operational.set(dashboard),
      error: () => this.operational.set(null),
    });

    this.analyticsService.safety().subscribe({
      next: (dashboard) => this.safety.set(dashboard),
      error: () => this.safety.set(null),
    });
  }
}
