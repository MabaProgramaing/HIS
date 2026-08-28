import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WorkforcePlanningRow, WorkforcePlanningSummary } from './workforce-planning.models';
import { WorkforcePlanningService } from './workforce-planning.service';

function firstDayOfMonth(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-01`;
}

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-hr-workforce-planning-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'workforcePlanning.title' | translate }}</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'common.facility' | translate }}
            <select class="dashboard-page__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">{{ 'workforcePlanning.filters.allFacilities' | translate }}</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>

          @if (facilityId()) {
            <label class="dashboard-page__field">
              {{ 'workforcePlanning.filters.orgUnit' | translate }}
              <select class="dashboard-page__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">{{ 'workforcePlanning.filters.allOrgUnits' | translate }}</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }

          <label class="dashboard-page__field">
            {{ 'workforcePlanning.filters.periodStart' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="periodStart()" (ngModelChange)="onPeriodStartChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'workforcePlanning.filters.periodEnd' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="periodEnd()" (ngModelChange)="onPeriodEndChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'workforcePlanning.filters.retirementAge' | translate }}
            <input class="dashboard-page__select" type="number" [ngModel]="retirementAge()" (ngModelChange)="onRetirementAgeChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'workforcePlanning.filters.retirementRiskWindowYears' | translate }}
            <input
              class="dashboard-page__select"
              type="number"
              [ngModel]="retirementRiskWindowYears()"
              (ngModelChange)="onRetirementRiskWindowChange($event)"
            />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'workforcePlanning.loading' | translate }}</p>
        } @else if (summary(); as s) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.currentHeadcount' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().currentHeadcount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.requiredHeadcount' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().requiredHeadcount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.currentFte' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().currentFte | number: '1.1-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.vacancies' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="totals().vacancies > 0">{{ totals().vacancies }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.avgTurnoverRate' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().avgTurnoverRate === null ? '—' : (totals().avgTurnoverRate | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.avgAbsenceRate' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().avgAbsenceRate === null ? '—' : (totals().avgAbsenceRate | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.overtimeHours' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().overtimeHours | number: '1.0-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.overtimeCost' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().overtimeCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.retirementRiskHeadcount' | translate }}</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="totals().retirementRiskHeadcount > 0">
                {{ totals().retirementRiskHeadcount }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">{{ 'workforcePlanning.kpi.laborCost' | translate }}</span>
              <span class="dashboard-page__kpi-value">{{ totals().laborCost | number: '1.0-2' }}</span>
            </div>
          </div>

          <h2 class="dashboard-page__section-title">{{ 'workforcePlanning.sectionByOrgUnit' | translate }}</h2>

          @if (s.rows.length === 0) {
            <p class="dashboard-page__empty">{{ 'workforcePlanning.empty' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'workforcePlanning.table.orgUnit' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.facility' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.currentHc' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.currentFte' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.requiredHc' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.requiredFte' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.vacancies' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.turnoverPercent' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.absencePercent' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.otHours' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.otCost' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.retirementRiskHc' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.laborCost' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of s.rows; track row.orgUnitId) {
                    <tr>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.facilityName ?? '—' }}</td>
                      <td>{{ row.currentHeadcount }}</td>
                      <td>{{ row.currentFte | number: '1.1-1' }}</td>
                      <td>{{ row.requiredHeadcount }}</td>
                      <td>{{ row.requiredFte === null ? '—' : (row.requiredFte | number: '1.1-1') }}</td>
                      <td [class.dashboard-page__cell--danger]="row.vacancies > 0">{{ row.vacancies }}</td>
                      <td>{{ row.turnoverRatePercent === null ? '—' : (row.turnoverRatePercent | number: '1.1-1') + '%' }}</td>
                      <td>{{ row.absenceRatePercent === null ? '—' : (row.absenceRatePercent | number: '1.1-1') + '%' }}</td>
                      <td>{{ row.overtimeHours | number: '1.0-1' }}</td>
                      <td>{{ row.overtimeCost | number: '1.0-2' }}</td>
                      <td [class.dashboard-page__cell--danger]="row.retirementRiskHeadcount > 0">{{ row.retirementRiskHeadcount }}</td>
                      <td>{{ row.laborCost | number: '1.0-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">{{ 'workforcePlanning.toast.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './workforce-planning.page.scss',
})
export class WorkforcePlanningPage {
  private readonly planningService = inject(WorkforcePlanningService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly periodStart = signal(firstDayOfMonth());
  protected readonly periodEnd = signal(today());
  protected readonly retirementAge = signal(60);
  protected readonly retirementRiskWindowYears = signal(5);
  protected readonly summary = signal<WorkforcePlanningSummary | null>(null);
  protected readonly loading = signal(false);

  protected readonly totals = computed(() => this.computeTotals(this.summary()?.rows ?? []));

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

  protected onPeriodStartChange(value: string): void {
    this.periodStart.set(value);
    this.load();
  }

  protected onPeriodEndChange(value: string): void {
    this.periodEnd.set(value);
    this.load();
  }

  protected onRetirementAgeChange(value: number): void {
    this.retirementAge.set(value || 60);
    this.load();
  }

  protected onRetirementRiskWindowChange(value: number): void {
    this.retirementRiskWindowYears.set(value || 5);
    this.load();
  }

  private computeTotals(rows: WorkforcePlanningRow[]) {
    const turnoverRates = rows.map((r) => r.turnoverRatePercent).filter((v): v is number => v !== null);
    const absenceRates = rows.map((r) => r.absenceRatePercent).filter((v): v is number => v !== null);

    return {
      currentHeadcount: rows.reduce((sum, r) => sum + r.currentHeadcount, 0),
      requiredHeadcount: rows.reduce((sum, r) => sum + r.requiredHeadcount, 0),
      currentFte: rows.reduce((sum, r) => sum + r.currentFte, 0),
      vacancies: rows.reduce((sum, r) => sum + r.vacancies, 0),
      avgTurnoverRate: turnoverRates.length === 0 ? null : turnoverRates.reduce((sum, v) => sum + v, 0) / turnoverRates.length,
      avgAbsenceRate: absenceRates.length === 0 ? null : absenceRates.reduce((sum, v) => sum + v, 0) / absenceRates.length,
      overtimeHours: rows.reduce((sum, r) => sum + r.overtimeHours, 0),
      overtimeCost: rows.reduce((sum, r) => sum + r.overtimeCost, 0),
      retirementRiskHeadcount: rows.reduce((sum, r) => sum + r.retirementRiskHeadcount, 0),
      laborCost: rows.reduce((sum, r) => sum + r.laborCost, 0),
    };
  }

  private load(): void {
    this.loading.set(true);

    this.planningService
      .getSummary(this.periodStart(), this.periodEnd(), this.facilityId(), this.orgUnitId(), this.retirementAge(), this.retirementRiskWindowYears())
      .subscribe({
        next: (summary) => {
          this.summary.set(summary);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('workforcePlanning.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
