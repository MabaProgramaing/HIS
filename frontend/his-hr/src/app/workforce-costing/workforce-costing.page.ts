import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { WorkforceCostingReport, WorkforceCostingRow } from './workforce-costing.models';
import { WorkforceCostingService } from './workforce-costing.service';

function firstDayOfMonth(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-01`;
}

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-hr-workforce-costing-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>Workforce Costing</h1>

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
            Cost Center
            <select class="dashboard-page__select" [ngModel]="costCenterId()" (ngModelChange)="onCostCenterChange($event)">
              <option [ngValue]="null">All cost centers</option>
              @for (cc of costCenters(); track cc.id) {
                <option [ngValue]="cc.id">{{ cc.name }}</option>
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
        } @else if (report(); as r) {
          <div class="dashboard-page__kpi-grid">
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Salary Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().salaryCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Overtime Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().overtimeCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Allowance Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().allowanceCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Insurance Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().insuranceCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Employer Contribution</span>
              <span class="dashboard-page__kpi-value">{{ totals().employerContributionCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Benefit Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().benefitCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Training Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().trainingCost | number: '1.0-2' }}</span>
            </div>
            <div class="dashboard-page__kpi-card">
              <span class="dashboard-page__kpi-label">Total Cost</span>
              <span class="dashboard-page__kpi-value">{{ totals().totalCost | number: '1.0-2' }}</span>
            </div>
          </div>

          <div class="dashboard-page__note">{{ r.recruitmentCostNote }}</div>

          <h2 class="dashboard-page__section-title">By Cost Center</h2>

          @if (r.rows.length === 0) {
            <p class="dashboard-page__empty">No workforce costing data for this period/scope.</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>Org Unit</th>
                    <th>Cost Center</th>
                    <th>Salary</th>
                    <th>Overtime</th>
                    <th>Allowance</th>
                    <th>Insurance</th>
                    <th>Employer Contribution</th>
                    <th>Benefit</th>
                    <th>Training</th>
                    <th>Total</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of r.rows; track row.orgUnitId + (row.costCenterId ?? '')) {
                    <tr>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.costCenterName ?? '—' }}</td>
                      <td>{{ row.salaryCost | number: '1.0-2' }}</td>
                      <td>{{ row.overtimeCost | number: '1.0-2' }}</td>
                      <td>{{ row.allowanceCost | number: '1.0-2' }}</td>
                      <td>{{ row.insuranceCost | number: '1.0-2' }}</td>
                      <td>{{ row.employerContributionCost | number: '1.0-2' }}</td>
                      <td>{{ row.benefitCost | number: '1.0-2' }}</td>
                      <td>{{ row.trainingCost | number: '1.0-2' }}</td>
                      <td>{{ row.totalCost | number: '1.0-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">Failed to load workforce costing report.</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class WorkforceCostingPage {
  private readonly costingService = inject(WorkforceCostingService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly costCenterId = signal<string | null>(null);
  protected readonly periodStart = signal(firstDayOfMonth());
  protected readonly periodEnd = signal(today());
  protected readonly report = signal<WorkforceCostingReport | null>(null);
  protected readonly loading = signal(false);

  protected readonly totals = computed(() => this.computeTotals(this.report()?.rows ?? []));

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.costCenterService.list(null, null, false, 1, 200).subscribe((page) => this.costCenters.set([...page.items]));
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

  protected onCostCenterChange(value: string | null): void {
    this.costCenterId.set(value);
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

  private computeTotals(rows: WorkforceCostingRow[]) {
    return {
      salaryCost: rows.reduce((sum, r) => sum + r.salaryCost, 0),
      overtimeCost: rows.reduce((sum, r) => sum + r.overtimeCost, 0),
      allowanceCost: rows.reduce((sum, r) => sum + r.allowanceCost, 0),
      insuranceCost: rows.reduce((sum, r) => sum + r.insuranceCost, 0),
      employerContributionCost: rows.reduce((sum, r) => sum + r.employerContributionCost, 0),
      benefitCost: rows.reduce((sum, r) => sum + r.benefitCost, 0),
      trainingCost: rows.reduce((sum, r) => sum + r.trainingCost, 0),
      totalCost: rows.reduce((sum, r) => sum + r.totalCost, 0),
    };
  }

  private load(): void {
    this.loading.set(true);

    this.costingService.getReport(this.periodStart(), this.periodEnd(), this.facilityId(), this.orgUnitId(), this.costCenterId()).subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load workforce costing report.');
        this.loading.set(false);
      },
    });
  }
}
