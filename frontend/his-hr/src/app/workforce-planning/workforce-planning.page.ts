import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Workforce Planning</h1>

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

          @if (facilityId()) {
            <label class="dashboard-page__field">
              Org Unit
              <select class="dashboard-page__select" [ngModel]="orgUnitId()" (ngModelChange)="onOrgUnitChange($event)">
                <option [ngValue]="null">All org units</option>
                @for (unit of orgUnits(); track unit.id) {
                  <option [ngValue]="unit.id">{{ unit.name }}</option>
                }
              </select>
            </label>
          }

          <label class="dashboard-page__field">
            Period Start
            <input class="dashboard-page__select" type="date" [ngModel]="periodStart()" (ngModelChange)="onPeriodStartChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Period End
            <input class="dashboard-page__select" type="date" [ngModel]="periodEnd()" (ngModelChange)="onPeriodEndChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Retirement Age
            <input class="dashboard-page__select" type="number" [ngModel]="retirementAge()" (ngModelChange)="onRetirementAgeChange($event)" />
          </label>

          <label class="dashboard-page__field">
            Retirement Risk Window (years)
            <input
              class="dashboard-page__select"
              type="number"
              [ngModel]="retirementRiskWindowYears()"
              (ngModelChange)="onRetirementRiskWindowChange($event)"
            />
          </label>
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">Loading...</p>
        } @else if (summary(); as s) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Current Headcount</span>
              <span class="dashboard-page__kpi-value">{{ totals().currentHeadcount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Required Headcount</span>
              <span class="dashboard-page__kpi-value">{{ totals().requiredHeadcount }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Current FTE</span>
              <span class="dashboard-page__kpi-value">{{ totals().currentFte | number: '1.1-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Vacancies</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="totals().vacancies > 0">{{ totals().vacancies }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Avg. Turnover Rate</span>
              <span class="dashboard-page__kpi-value">{{ totals().avgTurnoverRate === null ? '—' : (totals().avgTurnoverRate | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Avg. Absence Rate</span>
              <span class="dashboard-page__kpi-value">{{ totals().avgAbsenceRate === null ? '—' : (totals().avgAbsenceRate | number: '1.1-1') + '%' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime Hours</span>
              <span class="dashboard-page__kpi-value">{{ totals().overtimeHours | number: '1.0-1' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().overtimeCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Retirement Risk Headcount</span>
              <span class="dashboard-page__kpi-value" [class.dashboard-page__kpi-value--danger]="totals().retirementRiskHeadcount > 0">
                {{ totals().retirementRiskHeadcount }}
              </span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Labor Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().laborCost | number: '1.0-2' }}</span>
            </div>
          </div>

          <h2 class="dashboard-page__section-title">By Org Unit</h2>

          @if (s.rows.length === 0) {
            <p class="dashboard-page__empty">No workforce planning data for this period/scope.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Org Unit</th>
                    <th>Facility</th>
                    <th>Current HC</th>
                    <th>Current FTE</th>
                    <th>Required HC</th>
                    <th>Required FTE</th>
                    <th>Vacancies</th>
                    <th>Turnover %</th>
                    <th>Absence %</th>
                    <th>OT Hours</th>
                    <th>OT Cost</th>
                    <th>Retirement Risk HC</th>
                    <th>Labor Cost</th>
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
          <p class="dashboard-page__empty">Failed to load workforce planning summary.</p>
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
          this.toastService.error('Failed to load workforce planning summary.');
          this.loading.set(false);
        },
      });
  }
}
