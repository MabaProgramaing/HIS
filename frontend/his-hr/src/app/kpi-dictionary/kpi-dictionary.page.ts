import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';

interface KpiDictionarySection {
  key: string;
  kpiKeys: string[];
}

/** Every section/kpi key here maps to `kpiDictionary.sections.*` / `kpiDictionary.kpis.*.name`+`.formula`
 * in the i18n catalogs -- content sourced directly from each calculator's own doc comments and code
 * (spec P2 gap-analysis finding: "KPI formulas are all real but documented only in code comments, not
 * in any admin-facing dictionary"), not restated from memory. A KPI reused across multiple dashboards
 * (e.g. Training Compliance) appears under each one with the same key, since it is genuinely the same
 * computation reused, not a separate definition. */
const SECTIONS: KpiDictionarySection[] = [
  {
    key: 'executiveHr',
    kpiKeys: [
      'headcount', 'fte', 'vacancyRate', 'turnoverRate', 'retentionRate', 'absenteeismRate',
      'overtimeHours', 'overtimeCost', 'laborCost', 'payrollCost', 'openRequisitions', 'avgPerformanceRating',
      'trainingCompliance', 'credentialCompliance',
    ],
  },
  {
    key: 'clinicalWorkforce',
    kpiKeys: [
      'staffByFacility', 'staffByOrgUnit', 'skillMix', 'currentCoverage', 'nursePhysicianCoverage',
      'credentialCompliance', 'trainingCompliance', 'licenseExpirations', 'privilegeCompliance',
      'onCallCount', 'overtimeRiskFindings',
    ],
  },
  {
    key: 'payroll',
    kpiKeys: [
      'grossPayroll', 'netPayroll', 'allowances', 'workforceCostingOvertimeCost', 'employerContributions',
      'departmentCost', 'costCenterCost', 'grossVariance', 'netVariance', 'payrollTrend',
    ],
  },
  {
    key: 'compliance',
    kpiKeys: ['credentialCompliance', 'trainingCompliance', 'licenseExpirations', 'vaccinationCompliance', 'contractExpirations'],
  },
  {
    key: 'dataQuality',
    kpiKeys: [
      'dqMissingNationalId', 'dqMissingBankAccount', 'dqMissingPersonalEmail',
      'dqForeignNationalityMissingWorkAuth', 'dqPositionFilledNoEmployee', 'dqContractPastEndDate',
    ],
  },
  {
    key: 'turnoverAnalytics',
    kpiKeys: ['totalTerminations', 'terminationsByReason', 'turnoverByDimension', 'tenureBucket'],
  },
  {
    key: 'workforcePlanning',
    kpiKeys: [
      'headcount', 'fte', 'requiredHeadcountPlanning', 'turnoverRate', 'retentionRate', 'absenteeismRate',
      'overtimeHours', 'overtimeCost', 'laborCost', 'retirementRiskHeadcount',
    ],
  },
  {
    key: 'workforceCosting',
    kpiKeys: [
      'salaryCost', 'workforceCostingOvertimeCost', 'allowanceCost', 'insuranceCost', 'employerContributions',
      'benefitCost', 'trainingCost', 'recruitmentCost', 'totalCost',
    ],
  },
  {
    key: 'staffingCoverage',
    kpiKeys: ['requiredHeadcountCoverage', 'coverageGap'],
  },
  {
    key: 'predictiveAnalytics',
    kpiKeys: [
      'turnoverRiskScore', 'credentialRenewalRisk', 'trainingGap', 'understaffingRisk', 'payrollAnomalies',
      'deferredCapabilitiesNote',
    ],
  },
];

@Component({
  selector: 'his-hr-kpi-dictionary-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'kpiDictionary.title' | translate }}</h1>
        <p class="dashboard-page__note">{{ 'kpiDictionary.intro' | translate }}</p>

        @for (section of sections; track section.key) {
          <div class="dashboard-page__section-title">{{ ('kpiDictionary.sections.' + section.key) | translate }}</div>
          <div class="dashboard-page__table-wrap">
            <table class="dashboard-page__table">
              <thead>
                <tr>
                  <th>{{ 'kpiDictionary.columns.kpi' | translate }}</th>
                  <th>{{ 'kpiDictionary.columns.formula' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (kpiKey of section.kpiKeys; track kpiKey) {
                  <tr>
                    <td>{{ ('kpiDictionary.kpis.' + kpiKey + '.name') | translate }}</td>
                    <td>{{ ('kpiDictionary.kpis.' + kpiKey + '.formula') | translate }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../workforce-planning/workforce-planning.page.scss',
})
export class KpiDictionaryPage {
  protected readonly sections = SECTIONS;
}
