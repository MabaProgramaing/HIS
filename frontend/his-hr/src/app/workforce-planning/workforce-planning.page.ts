import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService, localDateKey } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WorkforcePlanningScenario, WorkforcePlanningScenarioComparison } from './scenario.models';
import { WorkforcePlanningScenarioService } from './scenario.service';
import { WorkforcePlanningRow, WorkforcePlanningSummary } from './workforce-planning.models';
import { WorkforcePlanningService } from './workforce-planning.service';

type WorkforcePlanningTab = 'summary' | 'scenarios';

function firstDayOfMonth(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-01`;
}

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-hr-workforce-planning-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    HrNavComponent,
    DecimalPipe,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'workforcePlanning.title' | translate }}</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'summary'"
            [attr.aria-selected]="activeTab() === 'summary'"
            (click)="activeTab.set('summary')"
          >
            <i class="pi pi-chart-bar" aria-hidden="true"></i>
            {{ 'workforcePlanning.tabs.summary' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'scenarios'"
            [attr.aria-selected]="activeTab() === 'scenarios'"
            (click)="activeTab.set('scenarios')"
          >
            <i class="pi pi-sitemap" aria-hidden="true"></i>
            {{ 'workforcePlanning.tabs.scenarios' | translate }}
          </button>
        </div>

        @if (activeTab() === 'summary') {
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
        }

        @if (activeTab() === 'scenarios') {
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">
              {{ (editingScenarioId() ? 'workforcePlanning.scenarios.editTitle' : 'workforcePlanning.scenarios.newTitle') | translate }}
            </h2>

            <form (ngSubmit)="saveScenario()" class="master-data-page__form">
              <pf-dynamic-form [definition]="scenarioFormDefinition()" [form]="scenarioForm" />

              <div class="master-data-page__form-actions">
                @if (editingScenarioId()) {
                  <gl-button type="button" variant="secondary" (pressed)="cancelEditScenario()">{{ 'common.cancel' | translate }}</gl-button>
                }
                <gl-button [loading]="savingScenario()" [disabled]="!scenarioFormState.valid()" (pressed)="saveScenario()">
                  {{ (editingScenarioId() ? 'common.save' : 'common.create') | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'workforcePlanning.scenarios.listTitle' | translate }}</h2>
              <gl-button
                variant="secondary"
                [loading]="comparing()"
                [disabled]="selectedScenarioIds().length === 0"
                (pressed)="compareSelected()"
              >
                {{ 'workforcePlanning.scenarios.compareButton' | translate }} ({{ selectedScenarioIds().length }})
              </gl-button>
            </div>

            @if (scenarios().length === 0) {
              <p class="master-data-page__empty">{{ 'workforcePlanning.scenarios.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th></th>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'common.facility' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.periodStart' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.periodEnd' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.assumedAttritionRate' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.plannedNetHeadcountChange' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (scenario of scenarios(); track scenario.id) {
                      <tr>
                        <td>
                          <input
                            type="checkbox"
                            [checked]="isSelected(scenario.id)"
                            (change)="toggleSelected(scenario.id)"
                          />
                        </td>
                        <td>{{ scenario.name }}</td>
                        <td>{{ scenario.facilityName ?? ('workforcePlanning.filters.allFacilities' | translate) }}</td>
                        <td>{{ scenario.periodStart }}</td>
                        <td>{{ scenario.periodEnd }}</td>
                        <td>{{ scenario.assumedAnnualAttritionRatePercent | number: '1.1-1' }}%</td>
                        <td>{{ scenario.plannedNetHeadcountChange }}</td>
                        <td class="master-data-page__actions-col">
                          <gl-button variant="ghost" (pressed)="editScenario(scenario)">{{ 'common.edit' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="toggleScenarioActive(scenario)">
                            {{ (scenario.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                          </gl-button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>

          @if (comparison().length > 0) {
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'workforcePlanning.scenarios.comparisonTitle' | translate }}</h2>
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.assumedAttritionRate' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.plannedNetHeadcountChange' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.currentHeadcount' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.projectedHeadcount' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.currentLaborCost' | translate }}</th>
                      <th>{{ 'workforcePlanning.scenarios.projectedLaborCost' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (row of comparison(); track row.scenarioId) {
                      <tr>
                        <td>{{ row.name }}</td>
                        <td>{{ row.assumedAnnualAttritionRatePercent | number: '1.1-1' }}%</td>
                        <td>{{ row.plannedNetHeadcountChange }}</td>
                        <td>{{ row.currentHeadcount }}</td>
                        <td>{{ row.projectedHeadcount }}</td>
                        <td>{{ row.currentAnnualLaborCost | number: '1.0-2' }}</td>
                        <td>{{ row.projectedAnnualLaborCost | number: '1.0-2' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            </section>
          }
        </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['./workforce-planning.page.scss', '../multi-hospital-settings/multi-hospital-settings.page.scss'],
})
export class WorkforcePlanningPage {
  private readonly planningService = inject(WorkforcePlanningService);
  private readonly scenarioService = inject(WorkforcePlanningScenarioService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<WorkforcePlanningTab>('summary');

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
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

  protected readonly scenarios = signal<WorkforcePlanningScenario[]>([]);
  protected readonly savingScenario = signal(false);
  protected readonly editingScenarioId = signal<string | null>(null);
  protected readonly selectedScenarioIds = signal<string[]>([]);
  protected readonly comparison = signal<WorkforcePlanningScenarioComparison[]>([]);
  protected readonly comparing = signal(false);

  private static readonly SCENARIO_FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'facilityId', fieldType: 'select' },
    { key: 'periodStart', fieldType: 'date', required: true },
    { key: 'periodEnd', fieldType: 'date', required: true },
    { key: 'assumedAnnualAttritionRatePercent', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'plannedNetHeadcountChange', fieldType: 'number', required: true },
    { key: 'assumedAverageAnnualSalary', fieldType: 'number' },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly scenarioForm = buildFormGroup(
    { id: 'workforce-planning-scenario', fields: WorkforcePlanningPage.SCENARIO_FIELDS },
    { assumedAnnualAttritionRatePercent: 8, plannedNetHeadcountChange: 0 },
  );
  protected readonly scenarioFormState = trackFormInstanceState(this.scenarioForm);

  protected readonly scenarioFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [{ ...WorkforcePlanningPage.SCENARIO_FIELDS[0], label: this.translate.instant('common.name'), props: { placeholder: 'e.g. Baseline 2027' } }];

    if (!this.editingScenarioId()) {
      fields.push({ ...WorkforcePlanningPage.SCENARIO_FIELDS[1], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('workforcePlanning.filters.allFacilities') } });
    }

    fields.push(
      { ...WorkforcePlanningPage.SCENARIO_FIELDS[2], label: this.translate.instant('workforcePlanning.scenarios.periodStart') },
      { ...WorkforcePlanningPage.SCENARIO_FIELDS[3], label: this.translate.instant('workforcePlanning.scenarios.periodEnd') },
      { ...WorkforcePlanningPage.SCENARIO_FIELDS[4], label: this.translate.instant('workforcePlanning.scenarios.assumedAttritionRate') },
      { ...WorkforcePlanningPage.SCENARIO_FIELDS[5], label: this.translate.instant('workforcePlanning.scenarios.plannedNetHeadcountChange') },
      { ...WorkforcePlanningPage.SCENARIO_FIELDS[6], label: this.translate.instant('workforcePlanning.scenarios.assumedAverageSalary'), props: { placeholder: this.translate.instant('workforcePlanning.scenarios.assumedAverageSalaryPlaceholder') } },
      { ...WorkforcePlanningPage.SCENARIO_FIELDS[7], label: this.translate.instant('common.notes') },
    );

    return { id: 'workforce-planning-scenario', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
    this.loadScenarios();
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

  // --- Scenarios (P2 gap-analysis finding: no cross-scenario workforce-planning comparison, spec §86) ---

  protected editScenario(scenario: WorkforcePlanningScenario): void {
    this.editingScenarioId.set(scenario.id);
    this.scenarioForm.patchValue({
      name: scenario.name,
      periodStart: scenario.periodStart,
      periodEnd: scenario.periodEnd,
      assumedAnnualAttritionRatePercent: scenario.assumedAnnualAttritionRatePercent,
      plannedNetHeadcountChange: scenario.plannedNetHeadcountChange,
      assumedAverageAnnualSalary: scenario.assumedAverageAnnualSalary,
      notes: scenario.notes ?? '',
    });
  }

  protected cancelEditScenario(): void {
    this.editingScenarioId.set(null);
    this.scenarioForm.reset({ facilityId: null, assumedAnnualAttritionRatePercent: 8, plannedNetHeadcountChange: 0, assumedAverageAnnualSalary: null, notes: '' });
  }

  protected saveScenario(): void {
    if (this.scenarioForm.invalid) {
      return;
    }

    const value = this.scenarioForm.getRawValue();
    const editingId = this.editingScenarioId();
    this.savingScenario.set(true);

    const request$: Observable<unknown> = editingId
      ? this.scenarioService.update({
          id: editingId,
          name: value.name,
          periodStart: value.periodStart,
          periodEnd: value.periodEnd,
          assumedAnnualAttritionRatePercent: value.assumedAnnualAttritionRatePercent,
          plannedNetHeadcountChange: value.plannedNetHeadcountChange,
          assumedAverageAnnualSalary: value.assumedAverageAnnualSalary,
          notes: value.notes || null,
        })
      : this.scenarioService.create(
          {
            name: value.name,
            facilityId: value.facilityId,
            orgUnitId: null,
            periodStart: value.periodStart,
            periodEnd: value.periodEnd,
            assumedAnnualAttritionRatePercent: value.assumedAnnualAttritionRatePercent,
            plannedNetHeadcountChange: value.plannedNetHeadcountChange,
            assumedAverageAnnualSalary: value.assumedAverageAnnualSalary,
            notes: value.notes || null,
          },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'workforcePlanning.scenarios.toast.updated' : 'workforcePlanning.scenarios.toast.created'));
        this.savingScenario.set(false);
        this.cancelEditScenario();
        this.loadScenarios();
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforcePlanning.scenarios.toast.saveFailed'));
        this.savingScenario.set(false);
      },
    });
  }

  protected toggleScenarioActive(scenario: WorkforcePlanningScenario): void {
    const nextActive = !scenario.isActive;

    this.scenarioService.setActive(scenario.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'workforcePlanning.scenarios.toast.activated' : 'workforcePlanning.scenarios.toast.deactivated'));
        this.loadScenarios();
      },
      error: () => this.toastService.error(this.translate.instant('workforcePlanning.scenarios.toast.updateStatusFailed')),
    });
  }

  protected isSelected(id: string): boolean {
    return this.selectedScenarioIds().includes(id);
  }

  protected toggleSelected(id: string): void {
    this.selectedScenarioIds.update((ids) => (ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id]));
  }

  protected compareSelected(): void {
    const ids = this.selectedScenarioIds();

    if (ids.length === 0) {
      return;
    }

    this.comparing.set(true);

    this.scenarioService.compare(ids).subscribe({
      next: (comparison) => {
        this.comparison.set(comparison);
        this.comparing.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('workforcePlanning.scenarios.toast.compareFailed'));
        this.comparing.set(false);
      },
    });
  }

  private loadScenarios(): void {
    this.scenarioService.list(false).subscribe((scenarios) => this.scenarios.set([...scenarios]));
  }
}
