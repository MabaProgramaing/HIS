import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WorkforceOperationsDashboard } from './workforce-operations.models';
import { WorkforceOperationsService } from './workforce-operations.service';

@Component({
  selector: 'his-hr-workforce-operations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'workforceOperations.title' | translate }}</h1>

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
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'workforceOperations.loading' | translate }}</p>
        } @else if (dashboard(); as d) {
          <p class="dashboard-page__section-title">{{ 'workforceOperations.asOfDate' | translate }}: {{ d.asOfDate }}</p>

          <h2 class="dashboard-page__section-title">{{ 'workforceOperations.sections.coverage' | translate }}</h2>
          @if (d.coverage.length === 0) {
            <p class="dashboard-page__empty">{{ 'workforceOperations.coverage.empty' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'workforcePlanning.table.orgUnit' | translate }}</th>
                    <th>{{ 'workforceOperations.coverage.job' | translate }}</th>
                    <th>{{ 'workforceOperations.coverage.metricType' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.requiredHc' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.currentHc' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.vacancies' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.coverage; track row.orgUnitId + row.jobId) {
                    <tr>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.jobName }}</td>
                      <td>{{ row.metricType }}</td>
                      <td>{{ row.requiredHeadcount }}</td>
                      <td>{{ row.currentHeadcount }}</td>
                      <td [class.dashboard-page__cell--danger]="row.gap > 0">{{ row.gap }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">{{ 'workforceOperations.sections.activeOnCall' | translate }}</h2>
          @if (d.activeOnCall.length === 0) {
            <p class="dashboard-page__empty">{{ 'workforceOperations.onCall.empty' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'shifts.assignments.employee' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.orgUnit' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'workforceOperations.onCall.priority' | translate }}</th>
                    <th>{{ 'workforceOperations.onCall.backup' | translate }}</th>
                    <th>{{ 'workforceOperations.onCall.until' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.activeOnCall; track row.id) {
                    <tr>
                      <td>{{ row.employeeName }}</td>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ row.type }}</td>
                      <td>{{ row.priority }}</td>
                      <td>{{ row.backupEmployeeName ?? '—' }}</td>
                      <td>{{ row.scheduledEnd }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <h2 class="dashboard-page__section-title">{{ 'workforceOperations.sections.unresolvedPunches' | translate }}</h2>
          @if (d.unresolvedPunchesToday.length === 0) {
            <p class="dashboard-page__empty">{{ 'workforceOperations.punches.empty' | translate }}</p>
          } @else {
            <div class="dashboard-page__table-wrap">
              <table class="dashboard-page__table">
                <thead>
                  <tr>
                    <th>{{ 'shifts.assignments.employee' | translate }}</th>
                    <th>{{ 'workforcePlanning.table.orgUnit' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of d.unresolvedPunchesToday; track row.employeeId) {
                    <tr>
                      <td>{{ row.employeeName }}</td>
                      <td>{{ row.orgUnitName }}</td>
                      <td>{{ (row.isAbsent ? 'workforceOperations.punches.absent' : 'workforceOperations.punches.missingPunch') | translate }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        } @else {
          <p class="dashboard-page__empty">{{ 'workforceOperations.toast.loadFailed' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class WorkforceOperationsPage {
  private readonly operationsService = inject(WorkforceOperationsService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly orgUnitId = signal<string | null>(null);
  protected readonly dashboard = signal<WorkforceOperationsDashboard | null>(null);
  protected readonly loading = signal(false);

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

  private load(): void {
    this.loading.set(true);

    this.operationsService.getDashboard(this.facilityId(), this.orgUnitId()).subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforceOperations.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
