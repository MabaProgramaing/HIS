import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthService, ModuleNavComponent, ModuleNavItem, PageTab } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';

interface HrNavPage {
  /** Translation key of the link label. */
  key: string;
  icon: string;
  routerLink: string;
  /** Permission the signed-in user must hold; absent means the link is always shown. */
  permission?: string;
}

interface HrNavFamily {
  /** Translation key of the sidebar label. */
  key: string;
  icon: string;
  /** Shown as a tab bar across the top of each of them; the sidebar row opens the first one. */
  tabs: HrNavPage[];
}

type HrNavEntry = (HrNavPage | HrNavFamily) & {
  /** Translation key of the section heading this item opens; only the first item of a section carries it. */
  groupKey?: string;
};

/**
 * HR module navigation. HR has a hundred-odd pages, the most in the suite, and listing each one gave
 * a sidebar nobody could scan. So pages that are kinds of the same thing (the four dashboards, the
 * steps of leaving) share one row and show as tabs across the top of the page, leaving the sidebar
 * with the forty-odd places a user actually goes. It is data rather than a hand-written template
 * because the shared nav renders it, so HR gets the same collapsible sections, search, active state
 * and RTL handling as every other module without a second implementation.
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

    {
      key: 'navHub.orgStructure',
      icon: 'pi-building',
      groupKey: 'navGroup.organization',
      tabs: [
        { key: 'nav.organizations', icon: 'pi-building', routerLink: '/organizations' },
        { key: 'nav.facilities', icon: 'pi-building-columns', routerLink: '/facilities' },
        { key: 'nav.orgUnits', icon: 'pi-sitemap', routerLink: '/org-units' },
        { key: 'nav.costCenters', icon: 'pi-wallet', routerLink: '/cost-centers' },
        { key: 'nav.multiHospitalSettings', icon: 'pi-globe', routerLink: '/multi-hospital-settings' },
      ],
    },
    { key: 'nav.staffDirectory', icon: 'pi-address-book', routerLink: '/staff-directory' },
    {
      key: 'navHub.hrSetup',
      icon: 'pi-cog',
      tabs: [
        { key: 'nav.hrRequestTypes', icon: 'pi-list-check', routerLink: '/hr-request-types' },
        { key: 'nav.businessRules', icon: 'pi-bolt', routerLink: '/business-rules', permission: 'hr:business-rules:manage' },
        { key: 'nav.bulkImport', icon: 'pi-upload', routerLink: '/bulk-import' },
        { key: 'nav.recordRetention', icon: 'pi-lock', routerLink: '/record-retention' },
      ],
    },

    { key: 'nav.employees', icon: 'pi-users', routerLink: '/employees', groupKey: 'navGroup.workforce' },
    {
      key: 'navHub.jobsPositions',
      icon: 'pi-briefcase',
      tabs: [
        { key: 'nav.jobs', icon: 'pi-briefcase', routerLink: '/jobs' },
        { key: 'nav.positions', icon: 'pi-id-card', routerLink: '/positions' },
        { key: 'nav.workforcePlan', icon: 'pi-clipboard', routerLink: '/workforce-establishments' },
        { key: 'nav.jobMasterData', icon: 'pi-tag', routerLink: '/job-master-data' },
      ],
    },
    { key: 'nav.workAuthorizations', icon: 'pi-verified', routerLink: '/work-authorizations' },
    {
      key: 'navGroup.recruitment',
      icon: 'pi-megaphone',
      tabs: [
        { key: 'nav.requisitions', icon: 'pi-megaphone', routerLink: '/requisitions' },
        { key: 'nav.candidates', icon: 'pi-user-plus', routerLink: '/candidates' },
        { key: 'nav.pipeline', icon: 'pi-compass', routerLink: '/applications' },
      ],
    },

    {
      key: 'navHub.joining',
      icon: 'pi-check-circle',
      groupKey: 'navGroup.employmentLifecycle',
      tabs: [
        { key: 'nav.contracts', icon: 'pi-file', routerLink: '/contracts' },
        { key: 'nav.onboarding', icon: 'pi-check-circle', routerLink: '/onboarding' },
        { key: 'nav.probation', icon: 'pi-hourglass', routerLink: '/probation' },
      ],
    },
    {
      key: 'navHub.documentsLetters',
      icon: 'pi-folder',
      tabs: [
        { key: 'nav.documents', icon: 'pi-folder', routerLink: '/documents' },
        { key: 'nav.letters', icon: 'pi-envelope', routerLink: '/letters' },
        { key: 'nav.policyDocuments', icon: 'pi-book', routerLink: '/policy-documents' },
      ],
    },
    {
      key: 'navHub.exit',
      icon: 'pi-sign-out',
      tabs: [
        { key: 'nav.resignationRequests', icon: 'pi-file-export', routerLink: '/resignation-requests' },
        { key: 'nav.offboarding', icon: 'pi-sign-out', routerLink: '/offboarding-cases' },
      ],
    },

    {
      key: 'navHub.credentialsPrivileges',
      icon: 'pi-stamp',
      groupKey: 'navGroup.credentialing',
      tabs: [
        { key: 'nav.credentials', icon: 'pi-stamp', routerLink: '/credentials' },
        { key: 'nav.privileging', icon: 'pi-key', routerLink: '/privileges' },
        { key: 'nav.committees', icon: 'pi-comments', routerLink: '/committees' },
      ],
    },
    {
      key: 'navHub.practitionerEvaluation',
      icon: 'pi-chart-line',
      tabs: [
        { key: 'nav.oppe', icon: 'pi-chart-line', routerLink: '/oppe' },
        { key: 'nav.fppe', icon: 'pi-search', routerLink: '/fppe' },
      ],
    },
    {
      key: 'navHub.jobDescriptionsCompetencies',
      icon: 'pi-star',
      tabs: [
        { key: 'nav.jobDescriptions', icon: 'pi-file-edit', routerLink: '/job-descriptions' },
        { key: 'nav.competencies', icon: 'pi-star', routerLink: '/competencies' },
      ],
    },

    {
      key: 'nav.attendance',
      icon: 'pi-calendar-clock',
      groupKey: 'navGroup.attendanceTime',
      tabs: [
        { key: 'nav.attendance', icon: 'pi-calendar-clock', routerLink: '/attendance' },
        { key: 'nav.attendanceAdjustments', icon: 'pi-pencil', routerLink: '/attendance-adjustments' },
        { key: 'nav.attendancePeriods', icon: 'pi-calendar-times', routerLink: '/attendance-periods' },
      ],
    },
    {
      key: 'navHub.attendanceSetup',
      icon: 'pi-clock',
      tabs: [
        { key: 'nav.shifts', icon: 'pi-clock', routerLink: '/shifts' },
        { key: 'nav.publicHolidays', icon: 'pi-calendar', routerLink: '/public-holidays' },
        { key: 'nav.biometricDevices', icon: 'pi-mobile', routerLink: '/biometric-devices' },
      ],
    },
    {
      key: 'navGroup.rostering',
      icon: 'pi-table',
      tabs: [
        { key: 'nav.rosterPeriods', icon: 'pi-table', routerLink: '/roster-periods' },
        { key: 'nav.rosterRequirements', icon: 'pi-list-check', routerLink: '/roster-requirements' },
        { key: 'nav.shiftMarketplace', icon: 'pi-sync', routerLink: '/shift-marketplace' },
      ],
    },
    {
      key: 'navHub.extraDuty',
      icon: 'pi-stopwatch',
      tabs: [
        { key: 'nav.overtime', icon: 'pi-stopwatch', routerLink: '/overtime' },
        { key: 'nav.onCall', icon: 'pi-phone', routerLink: '/on-call' },
        { key: 'nav.callBack', icon: 'pi-bolt', routerLink: '/call-back' },
      ],
    },
    {
      key: 'navGroup.leaveAbsence',
      icon: 'pi-calendar-minus',
      tabs: [
        { key: 'nav.leaveRequests', icon: 'pi-calendar-minus', routerLink: '/leave-requests' },
        { key: 'nav.leaveBalances', icon: 'pi-chart-pie', routerLink: '/leave-balances' },
        { key: 'nav.absences', icon: 'pi-ban', routerLink: '/absences' },
        { key: 'nav.leaveConfiguration', icon: 'pi-cog', routerLink: '/leave-config' },
      ],
    },

    {
      key: 'navGroup.payroll',
      icon: 'pi-money-bill',
      groupKey: 'navGroup.payrollCompensation',
      tabs: [
        { key: 'nav.payrollRuns', icon: 'pi-play', routerLink: '/payroll-runs' },
        { key: 'nav.payslips', icon: 'pi-receipt', routerLink: '/payslips' },
        { key: 'nav.bankPayments', icon: 'pi-credit-card', routerLink: '/payroll-bank-payments' },
        { key: 'nav.accounting', icon: 'pi-calculator', routerLink: '/payroll-accounting' },
        { key: 'nav.payrollComponents', icon: 'pi-sliders-h', routerLink: '/payroll-components' },
      ],
    },
    {
      key: 'navHub.compensation',
      icon: 'pi-dollar',
      tabs: [
        { key: 'nav.salaryStructures', icon: 'pi-chart-bar', routerLink: '/salary-structures' },
        { key: 'nav.compensationRequests', icon: 'pi-dollar', routerLink: '/compensation-requests' },
      ],
    },
    {
      key: 'navHub.benefitsInsurance',
      icon: 'pi-gift',
      tabs: [
        { key: 'nav.benefits', icon: 'pi-gift', routerLink: '/benefits' },
        { key: 'nav.insurance', icon: 'pi-shield', routerLink: '/insurance' },
        { key: 'nav.dependents', icon: 'pi-heart', routerLink: '/employee-dependents' },
      ],
    },
    {
      key: 'navHub.loansClaims',
      icon: 'pi-wallet',
      tabs: [
        { key: 'nav.loans', icon: 'pi-money-bill', routerLink: '/loans' },
        { key: 'nav.expenseClaims', icon: 'pi-wallet', routerLink: '/expense-claims' },
      ],
    },

    {
      key: 'navHub.performance',
      icon: 'pi-file-check',
      groupKey: 'navGroup.performanceTalent',
      tabs: [
        { key: 'nav.performanceReviews', icon: 'pi-file-check', routerLink: '/performance-reviews' },
        { key: 'nav.reviewCycles', icon: 'pi-refresh', routerLink: '/performance-review-cycles' },
        { key: 'nav.goals', icon: 'pi-flag', routerLink: '/goals' },
        { key: 'nav.calibration', icon: 'pi-sliders-v', routerLink: '/calibration-sessions' },
        { key: 'nav.improvementPlans', icon: 'pi-arrow-up', routerLink: '/performance-improvement-plans' },
      ],
    },
    { key: 'nav.training', icon: 'pi-graduation-cap', routerLink: '/training' },
    {
      key: 'navHub.talentCareers',
      icon: 'pi-crown',
      tabs: [
        { key: 'nav.careerDevelopment', icon: 'pi-map', routerLink: '/career-development' },
        { key: 'nav.successionPlans', icon: 'pi-crown', routerLink: '/succession-plans' },
        { key: 'nav.talentPool', icon: 'pi-star-fill', routerLink: '/talent-pool' },
        { key: 'nav.promotions', icon: 'pi-arrow-circle-up', routerLink: '/promotions' },
      ],
    },
    { key: 'nav.employeeSurveys', icon: 'pi-comment', routerLink: '/surveys' },

    {
      key: 'navHub.employeeRelations',
      icon: 'pi-exclamation-triangle',
      groupKey: 'navGroup.employeeRelationsHealth',
      tabs: [
        { key: 'nav.disciplinaryCases', icon: 'pi-exclamation-triangle', routerLink: '/disciplinary-cases' },
        { key: 'nav.grievances', icon: 'pi-flag-fill', routerLink: '/grievances' },
      ],
    },
    {
      key: 'navHub.healthSafety',
      icon: 'pi-heart-fill',
      tabs: [
        { key: 'nav.occupationalHealth', icon: 'pi-heart-fill', routerLink: '/occupational-health' },
        { key: 'nav.vaccinations', icon: 'pi-plus-circle', routerLink: '/vaccinations' },
        { key: 'nav.exposureIncidents', icon: 'pi-exclamation-circle', routerLink: '/exposure-incidents' },
        { key: 'nav.safetyIncidents', icon: 'pi-shield', routerLink: '/safety-incidents' },
      ],
    },

    {
      key: 'navHub.dashboards',
      icon: 'pi-gauge',
      groupKey: 'navGroup.workforcePlanningAnalytics',
      tabs: [
        { key: 'nav.executiveHrDashboard', icon: 'pi-gauge', routerLink: '/dashboards/executive' },
        { key: 'nav.clinicalWorkforceDashboard', icon: 'pi-heart-fill', routerLink: '/dashboards/clinical-workforce' },
        { key: 'nav.payrollDashboard', icon: 'pi-money-bill', routerLink: '/dashboards/payroll' },
        { key: 'nav.complianceDashboard', icon: 'pi-shield', routerLink: '/dashboards/compliance' },
        { key: 'nav.kpiDictionary', icon: 'pi-book', routerLink: '/kpi-dictionary' },
      ],
    },
    {
      key: 'navHub.reports',
      icon: 'pi-file',
      tabs: [
        { key: 'nav.employeeReports', icon: 'pi-file', routerLink: '/reports/employee' },
        { key: 'nav.workforceReports', icon: 'pi-users', routerLink: '/reports/workforce' },
        { key: 'nav.credentialingReports', icon: 'pi-file-check', routerLink: '/reports/credentialing' },
        { key: 'nav.attendanceReports', icon: 'pi-calendar', routerLink: '/reports/attendance' },
        { key: 'nav.rosterReports', icon: 'pi-table', routerLink: '/reports/roster' },
        { key: 'nav.leaveReports', icon: 'pi-file', routerLink: '/reports/leave' },
        { key: 'nav.payrollReports', icon: 'pi-chart-pie', routerLink: '/reports/payroll' },
        { key: 'nav.performanceReports', icon: 'pi-chart-line', routerLink: '/reports/performance' },
        { key: 'nav.trainingReports', icon: 'pi-graduation-cap', routerLink: '/reports/training' },
      ],
    },
    {
      key: 'navHub.staffingPlanning',
      icon: 'pi-map',
      tabs: [
        { key: 'nav.workforcePlanning', icon: 'pi-map', routerLink: '/workforce-planning' },
        { key: 'nav.staffingStandards', icon: 'pi-sliders-h', routerLink: '/staffing-standards' },
        { key: 'nav.workloadAssessments', icon: 'pi-chart-bar', routerLink: '/workload-assessments' },
        { key: 'nav.workforceCosting', icon: 'pi-calculator', routerLink: '/workforce-costing' },
      ],
    },
    { key: 'nav.workforceOperations', icon: 'pi-th-large', routerLink: '/workforce-operations' },
    { key: 'nav.complianceExceptions', icon: 'pi-exclamation-triangle', routerLink: '/compliance-exceptions' },
    { key: 'nav.hrCalendar', icon: 'pi-calendar', routerLink: '/hr-calendar' },
    { key: 'nav.predictiveAnalytics', icon: 'pi-sparkles', routerLink: '/predictive-analytics' },
    { key: 'nav.integrationHub', icon: 'pi-share-alt', routerLink: '/integration-hub' },

    { key: 'nav.tickets', icon: 'pi-ticket', routerLink: '/hr-tickets', groupKey: 'navGroup.hrServiceDesk' },
    { key: 'nav.employeeAssets', icon: 'pi-desktop', routerLink: '/employee-assets' },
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

    const result: ModuleNavItem[] = [];
    let pendingGroup: string | undefined;

    for (const entry of this.entries) {
      if (entry.groupKey) {
        pendingGroup = entry.groupKey;
      }

      const item = this.toItem(entry);

      if (!item) {
        continue;
      }

      // The heading moves down to the first item that survives, so a section whose opening link was
      // filtered out keeps its heading instead of losing it.
      result.push({ ...item, group: pendingGroup ? this.translate.instant(pendingGroup) : undefined });

      pendingGroup = undefined;
    }

    return result;
  });

  private toItem(entry: HrNavEntry): ModuleNavItem | undefined {
    if (!('tabs' in entry)) {
      return this.isGranted(entry) ? this.toTab(entry) : undefined;
    }

    // A family drops the pages its user may not open, and the row itself once none are left.
    const tabs = entry.tabs.filter((tab) => this.isGranted(tab)).map((tab) => this.toTab(tab));

    return tabs.length === 0
      ? undefined
      : { label: this.translate.instant(entry.key), icon: entry.icon, routerLink: tabs[0].routerLink, tabs };
  }

  private isGranted(page: HrNavPage): boolean {
    return !page.permission || this.permissions().has(page.permission);
  }

  private toTab(page: HrNavPage): PageTab {
    return { label: this.translate.instant(page.key), icon: page.icon, routerLink: page.routerLink };
  }
}
