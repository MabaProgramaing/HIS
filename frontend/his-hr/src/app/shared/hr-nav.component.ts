import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthService, ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';

interface HrNavEntry {
  /** Translation key of the link label. */
  key: string;
  icon: string;
  routerLink: string;
  /** Translation key of the section heading this item opens; only the first item of a section carries it. */
  groupKey?: string;
  /** Permission the signed-in user must hold; absent means the link is always shown. */
  permission?: string;
}

/**
 * HR module navigation. A hundred and one links across sixteen areas is the largest menu in the
 * suite, which is exactly why it is data rather than a hand-written template: the shared nav renders
 * it, so HR gets the same collapsible sections, active state and RTL handling as every other module
 * without a second implementation.
 *
 * Labels are resolved with TranslateService.instant() inside the computed rather than the pipe,
 * because ModuleNavItem takes a plain string; reading currentLang() keeps it reactive to a language
 * switch, the same approach his-inventory already uses.
 */
@Component({
  selector: 'his-hr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `
    <gl-module-nav
      [items]="items()"
      [searchPlaceholder]="searchText().placeholder"
      [noResultsLabel]="searchText().noResults"
      [clearLabel]="searchText().clear"
    />
  `,
})
export class HrNavComponent {
  private readonly authService = inject(AuthService);
  private readonly translate = inject(TranslateService);

  private readonly entries: HrNavEntry[] = [
    { key: 'nav.myEss', icon: 'pi-user', routerLink: '/ess', groupKey: 'navGroup.selfService' },
    { key: 'nav.mss', icon: 'pi-users', routerLink: '/mss' },
    { key: 'nav.notifications', icon: 'pi-bell', routerLink: '/notifications', permission: 'hr:ess:access' },

    { key: 'nav.organizations', icon: 'pi-building', routerLink: '/organizations', groupKey: 'navGroup.organization' },
    { key: 'nav.facilities', icon: 'pi-building-columns', routerLink: '/facilities' },
    { key: 'nav.orgUnits', icon: 'pi-sitemap', routerLink: '/org-units' },
    { key: 'nav.costCenters', icon: 'pi-wallet', routerLink: '/cost-centers' },
    { key: 'nav.multiHospitalSettings', icon: 'pi-globe', routerLink: '/multi-hospital-settings' },
    { key: 'nav.staffDirectory', icon: 'pi-address-book', routerLink: '/staff-directory' },
    { key: 'nav.hrRequestTypes', icon: 'pi-list-check', routerLink: '/hr-request-types' },
    { key: 'nav.bulkImport', icon: 'pi-upload', routerLink: '/bulk-import' },
    { key: 'nav.recordRetention', icon: 'pi-lock', routerLink: '/record-retention' },

    { key: 'nav.jobMasterData', icon: 'pi-tag', routerLink: '/job-master-data', groupKey: 'navGroup.workforce' },
    { key: 'nav.jobs', icon: 'pi-briefcase', routerLink: '/jobs' },
    { key: 'nav.workforcePlan', icon: 'pi-clipboard', routerLink: '/workforce-establishments' },
    { key: 'nav.positions', icon: 'pi-id-card', routerLink: '/positions' },
    { key: 'nav.employees', icon: 'pi-users', routerLink: '/employees' },
    { key: 'nav.workAuthorizations', icon: 'pi-verified', routerLink: '/work-authorizations' },

    { key: 'nav.contracts', icon: 'pi-file', routerLink: '/contracts', groupKey: 'navGroup.employmentLifecycle' },
    { key: 'nav.onboarding', icon: 'pi-check-circle', routerLink: '/onboarding' },
    { key: 'nav.probation', icon: 'pi-hourglass', routerLink: '/probation' },
    { key: 'nav.documents', icon: 'pi-folder', routerLink: '/documents' },
    { key: 'nav.policyDocuments', icon: 'pi-book', routerLink: '/policy-documents' },
    { key: 'nav.letters', icon: 'pi-envelope', routerLink: '/letters' },
    { key: 'nav.offboarding', icon: 'pi-sign-out', routerLink: '/offboarding-cases' },
    { key: 'nav.resignationRequests', icon: 'pi-file-export', routerLink: '/resignation-requests' },

    { key: 'nav.requisitions', icon: 'pi-megaphone', routerLink: '/requisitions', groupKey: 'navGroup.recruitment' },
    { key: 'nav.candidates', icon: 'pi-user-plus', routerLink: '/candidates' },
    { key: 'nav.pipeline', icon: 'pi-compass', routerLink: '/applications' },

    { key: 'nav.credentials', icon: 'pi-stamp', routerLink: '/credentials', groupKey: 'navGroup.credentialing' },
    { key: 'nav.privileging', icon: 'pi-key', routerLink: '/privileges' },
    { key: 'nav.committees', icon: 'pi-comments', routerLink: '/committees' },
    { key: 'nav.oppe', icon: 'pi-chart-line', routerLink: '/oppe' },
    { key: 'nav.fppe', icon: 'pi-search', routerLink: '/fppe' },
    { key: 'nav.jobDescriptions', icon: 'pi-file-edit', routerLink: '/job-descriptions' },
    { key: 'nav.competencies', icon: 'pi-star', routerLink: '/competencies' },

    { key: 'nav.shifts', icon: 'pi-clock', routerLink: '/shifts', groupKey: 'navGroup.attendanceTime' },
    { key: 'nav.publicHolidays', icon: 'pi-calendar', routerLink: '/public-holidays' },
    { key: 'nav.biometricDevices', icon: 'pi-mobile', routerLink: '/biometric-devices' },
    { key: 'nav.attendance', icon: 'pi-calendar-clock', routerLink: '/attendance' },
    { key: 'nav.attendanceAdjustments', icon: 'pi-pencil', routerLink: '/attendance-adjustments' },
    { key: 'nav.attendancePeriods', icon: 'pi-calendar-times', routerLink: '/attendance-periods' },

    {
      key: 'nav.rosterRequirements',
      icon: 'pi-list-check',
      routerLink: '/roster-requirements',
      groupKey: 'navGroup.rostering',
    },
    { key: 'nav.rosterPeriods', icon: 'pi-table', routerLink: '/roster-periods' },
    { key: 'nav.shiftMarketplace', icon: 'pi-sync', routerLink: '/shift-marketplace' },
    { key: 'nav.onCall', icon: 'pi-phone', routerLink: '/on-call' },
    { key: 'nav.callBack', icon: 'pi-bolt', routerLink: '/call-back' },
    { key: 'nav.overtime', icon: 'pi-stopwatch', routerLink: '/overtime' },

    { key: 'nav.leaveConfiguration', icon: 'pi-cog', routerLink: '/leave-config', groupKey: 'navGroup.leaveAbsence' },
    { key: 'nav.leaveRequests', icon: 'pi-calendar-minus', routerLink: '/leave-requests' },
    { key: 'nav.leaveBalances', icon: 'pi-chart-pie', routerLink: '/leave-balances' },
    { key: 'nav.absences', icon: 'pi-ban', routerLink: '/absences' },

    { key: 'nav.payrollComponents', icon: 'pi-sliders-h', routerLink: '/payroll-components', groupKey: 'navGroup.payroll' },
    { key: 'nav.payrollRuns', icon: 'pi-play', routerLink: '/payroll-runs' },
    { key: 'nav.payslips', icon: 'pi-receipt', routerLink: '/payslips' },
    { key: 'nav.bankPayments', icon: 'pi-credit-card', routerLink: '/payroll-bank-payments' },
    { key: 'nav.accounting', icon: 'pi-calculator', routerLink: '/payroll-accounting' },

    {
      key: 'nav.salaryStructures',
      icon: 'pi-chart-bar',
      routerLink: '/salary-structures',
      groupKey: 'navGroup.compensationBenefits',
    },
    { key: 'nav.compensationRequests', icon: 'pi-dollar', routerLink: '/compensation-requests' },
    { key: 'nav.dependents', icon: 'pi-heart', routerLink: '/employee-dependents' },
    { key: 'nav.benefits', icon: 'pi-gift', routerLink: '/benefits' },
    { key: 'nav.insurance', icon: 'pi-shield', routerLink: '/insurance' },
    { key: 'nav.loans', icon: 'pi-money-bill', routerLink: '/loans' },
    { key: 'nav.expenseClaims', icon: 'pi-wallet', routerLink: '/expense-claims' },

    {
      key: 'nav.reviewCycles',
      icon: 'pi-refresh',
      routerLink: '/performance-review-cycles',
      groupKey: 'navGroup.performanceTalent',
    },
    { key: 'nav.performanceReviews', icon: 'pi-file-check', routerLink: '/performance-reviews' },
    { key: 'nav.goals', icon: 'pi-flag', routerLink: '/goals' },
    { key: 'nav.calibration', icon: 'pi-sliders-v', routerLink: '/calibration-sessions' },
    { key: 'nav.improvementPlans', icon: 'pi-arrow-up', routerLink: '/performance-improvement-plans' },
    { key: 'nav.training', icon: 'pi-graduation-cap', routerLink: '/training' },
    { key: 'nav.employeeSurveys', icon: 'pi-comment', routerLink: '/surveys' },
    { key: 'nav.careerDevelopment', icon: 'pi-map', routerLink: '/career-development' },
    { key: 'nav.successionPlans', icon: 'pi-crown', routerLink: '/succession-plans' },
    { key: 'nav.talentPool', icon: 'pi-star-fill', routerLink: '/talent-pool' },
    { key: 'nav.promotions', icon: 'pi-arrow-circle-up', routerLink: '/promotions' },

    {
      key: 'nav.disciplinaryCases',
      icon: 'pi-exclamation-triangle',
      routerLink: '/disciplinary-cases',
      groupKey: 'navGroup.employeeRelationsHealth',
    },
    { key: 'nav.grievances', icon: 'pi-flag-fill', routerLink: '/grievances' },
    { key: 'nav.occupationalHealth', icon: 'pi-heart-fill', routerLink: '/occupational-health' },
    { key: 'nav.vaccinations', icon: 'pi-plus-circle', routerLink: '/vaccinations' },
    { key: 'nav.exposureIncidents', icon: 'pi-exclamation-circle', routerLink: '/exposure-incidents' },
    { key: 'nav.safetyIncidents', icon: 'pi-shield', routerLink: '/safety-incidents' },

    {
      key: 'nav.staffingStandards',
      icon: 'pi-sliders-h',
      routerLink: '/staffing-standards',
      groupKey: 'navGroup.workforcePlanningAnalytics',
    },
    { key: 'nav.workloadAssessments', icon: 'pi-chart-bar', routerLink: '/workload-assessments' },
    { key: 'nav.workforcePlanning', icon: 'pi-map', routerLink: '/workforce-planning' },
    { key: 'nav.workforceCosting', icon: 'pi-calculator', routerLink: '/workforce-costing' },
    { key: 'nav.workforceOperations', icon: 'pi-th-large', routerLink: '/workforce-operations' },
    { key: 'nav.kpiDictionary', icon: 'pi-book', routerLink: '/kpi-dictionary' },
    { key: 'nav.employeeReports', icon: 'pi-file', routerLink: '/reports/employee' },
    { key: 'nav.workforceReports', icon: 'pi-users', routerLink: '/reports/workforce' },
    { key: 'nav.credentialingReports', icon: 'pi-file-check', routerLink: '/reports/credentialing' },
    { key: 'nav.attendanceReports', icon: 'pi-calendar', routerLink: '/reports/attendance' },
    { key: 'nav.rosterReports', icon: 'pi-table', routerLink: '/reports/roster' },
    { key: 'nav.leaveReports', icon: 'pi-file', routerLink: '/reports/leave' },
    { key: 'nav.payrollReports', icon: 'pi-chart-pie', routerLink: '/reports/payroll' },
    { key: 'nav.performanceReports', icon: 'pi-chart-line', routerLink: '/reports/performance' },
    { key: 'nav.trainingReports', icon: 'pi-graduation-cap', routerLink: '/reports/training' },
    { key: 'nav.executiveHrDashboard', icon: 'pi-gauge', routerLink: '/dashboards/executive' },
    { key: 'nav.clinicalWorkforceDashboard', icon: 'pi-heart-fill', routerLink: '/dashboards/clinical-workforce' },
    { key: 'nav.payrollDashboard', icon: 'pi-money-bill', routerLink: '/dashboards/payroll' },
    { key: 'nav.complianceDashboard', icon: 'pi-shield', routerLink: '/dashboards/compliance' },
    { key: 'nav.complianceExceptions', icon: 'pi-exclamation-triangle', routerLink: '/compliance-exceptions' },
    { key: 'nav.hrCalendar', icon: 'pi-calendar', routerLink: '/hr-calendar' },
    { key: 'nav.predictiveAnalytics', icon: 'pi-sparkles', routerLink: '/predictive-analytics' },
    { key: 'nav.integrationHub', icon: 'pi-share-alt', routerLink: '/integration-hub' },

    { key: 'nav.tickets', icon: 'pi-ticket', routerLink: '/hr-tickets', groupKey: 'navGroup.hrServiceDesk' },
    { key: 'nav.employeeAssets', icon: 'pi-desktop', routerLink: '/employee-assets' },

    {
      key: 'nav.businessRules',
      icon: 'pi-list-check',
      routerLink: '/business-rules',
      groupKey: 'navGroup.automation',
      permission: 'hr:business-rules:manage',
    },
  ];

  protected readonly searchText = computed(() => {
    this.translate.currentLang();

    return {
      placeholder: this.translate.instant('navSearch.placeholder'),
      noResults: this.translate.instant('navSearch.noResults'),
      clear: this.translate.instant('navSearch.clear'),
    };
  });

  private readonly permissions = computed(() => new Set(this.authService.currentUser()?.permissions ?? []));

  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Reading currentLang() makes this computed re-run on language switch.
    this.translate.currentLang();

    const granted = this.permissions();
    const result: ModuleNavItem[] = [];
    let pendingGroup: string | undefined;

    for (const entry of this.entries) {
      if (entry.groupKey) {
        pendingGroup = entry.groupKey;
      }

      if (entry.permission && !granted.has(entry.permission)) {
        continue;
      }

      // The heading moves down to the first item that survives, so a section whose opening link was
      // filtered out keeps its heading instead of losing it.
      result.push({
        label: this.translate.instant(entry.key),
        icon: entry.icon,
        routerLink: entry.routerLink,
        group: pendingGroup ? this.translate.instant(pendingGroup) : undefined,
      });

      pendingGroup = undefined;
    }

    return result;
  });
}
