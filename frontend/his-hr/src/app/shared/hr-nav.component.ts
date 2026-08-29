import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
  selector: 'his-hr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive, TranslatePipe],
  template: `
    <nav class="hr-nav">
      <span class="hr-nav__group-title">{{ 'navGroup.selfService' | translate }}</span>
      <a class="hr-nav__link" routerLink="/ess" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-user" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.myEss' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/mss" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-users" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.mss' | translate }}</span>
      </a>
      @if (showEssAccess()) {
        <a class="hr-nav__link" routerLink="/notifications" routerLinkActive="hr-nav__link--active">
          <i class="hr-nav__icon pi pi-bell" aria-hidden="true"></i>
          <span class="hr-nav__label">{{ 'nav.notifications' | translate }}</span>
        </a>
      }

      <span class="hr-nav__group-title">{{ 'navGroup.organization' | translate }}</span>
      <a class="hr-nav__link" routerLink="/organizations" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-building" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.organizations' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/facilities" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-building-columns" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.facilities' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/org-units" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sitemap" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.orgUnits' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/staff-directory" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-address-book" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.staffDirectory' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/hr-request-types" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-list-check" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.hrRequestTypes' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/cost-centers" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-wallet" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.costCenters' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/multi-hospital-settings" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-globe" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.multiHospitalSettings' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/bulk-import" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-upload" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.bulkImport' | translate }}</span>
      </a>

      <a class="hr-nav__link" routerLink="/record-retention" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-lock" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.recordRetention' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.workforce' | translate }}</span>
      <a class="hr-nav__link" routerLink="/job-master-data" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-tag" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.jobMasterData' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/jobs" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-briefcase" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.jobs' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-establishments" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-clipboard" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workforcePlan' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/positions" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-id-card" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.positions' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/employees" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-users" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.employees' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/work-authorizations" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-verified" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workAuthorizations' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.employmentLifecycle' | translate }}</span>
      <a class="hr-nav__link" routerLink="/contracts" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.contracts' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/onboarding" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-check-circle" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.onboarding' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/probation" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-hourglass" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.probation' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/documents" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-folder" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.documents' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/policy-documents" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-book" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.policyDocuments' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/letters" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-envelope" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.letters' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/offboarding-cases" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sign-out" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.offboarding' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/resignation-requests" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file-export" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.resignationRequests' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.recruitment' | translate }}</span>
      <a class="hr-nav__link" routerLink="/requisitions" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-megaphone" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.requisitions' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/candidates" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-user-plus" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.candidates' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/applications" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-compass" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.pipeline' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.credentialing' | translate }}</span>
      <a class="hr-nav__link" routerLink="/credentials" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-stamp" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.credentials' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/privileges" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-key" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.privileging' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/committees" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-comments" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.committees' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/oppe" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-chart-line" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.oppe' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/fppe" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-search" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.fppe' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/job-descriptions" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file-edit" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.jobDescriptions' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/competencies" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-star" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.competencies' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.attendanceTime' | translate }}</span>
      <a class="hr-nav__link" routerLink="/shifts" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-clock" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.shifts' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/public-holidays" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calendar" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.publicHolidays' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/biometric-devices" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-mobile" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.biometricDevices' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/attendance" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calendar-clock" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.attendance' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/attendance-adjustments" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-pencil" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.attendanceAdjustments' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/attendance-periods" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calendar-times" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.attendancePeriods' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.rostering' | translate }}</span>
      <a class="hr-nav__link" routerLink="/roster-requirements" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-list-check" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.rosterRequirements' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/roster-periods" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-table" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.rosterPeriods' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/shift-marketplace" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sync" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.shiftMarketplace' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/on-call" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-phone" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.onCall' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/call-back" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-bolt" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.callBack' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/overtime" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-stopwatch" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.overtime' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.leaveAbsence' | translate }}</span>
      <a class="hr-nav__link" routerLink="/leave-config" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-cog" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.leaveConfiguration' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/leave-requests" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calendar-minus" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.leaveRequests' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/leave-balances" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-chart-pie" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.leaveBalances' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/absences" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-ban" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.absences' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.payroll' | translate }}</span>
      <a class="hr-nav__link" routerLink="/payroll-components" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sliders-h" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.payrollComponents' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/payroll-runs" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-play" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.payrollRuns' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/payslips" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-receipt" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.payslips' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/payroll-bank-payments" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-credit-card" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.bankPayments' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/payroll-accounting" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calculator" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.accounting' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.compensationBenefits' | translate }}</span>
      <a class="hr-nav__link" routerLink="/salary-structures" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-chart-bar" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.salaryStructures' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/compensation-requests" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-dollar" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.compensationRequests' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/employee-dependents" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-heart" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.dependents' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/benefits" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-gift" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.benefits' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/insurance" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-shield" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.insurance' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/loans" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-money-bill" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.loans' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/expense-claims" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-wallet" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.expenseClaims' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.performanceTalent' | translate }}</span>
      <a class="hr-nav__link" routerLink="/performance-review-cycles" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-refresh" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.reviewCycles' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/performance-reviews" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file-check" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.performanceReviews' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/goals" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-flag" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.goals' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/calibration-sessions" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sliders-v" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.calibration' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/performance-improvement-plans" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-arrow-up" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.improvementPlans' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/training" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-graduation-cap" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.training' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/surveys" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-comment" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.employeeSurveys' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/career-development" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-map" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.careerDevelopment' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/succession-plans" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-crown" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.successionPlans' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/talent-pool" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-star-fill" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.talentPool' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/promotions" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-arrow-circle-up" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.promotions' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.employeeRelationsHealth' | translate }}</span>
      <a class="hr-nav__link" routerLink="/disciplinary-cases" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-exclamation-triangle" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.disciplinaryCases' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/grievances" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-flag-fill" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.grievances' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/occupational-health" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-heart-fill" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.occupationalHealth' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/vaccinations" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-plus-circle" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.vaccinations' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/exposure-incidents" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-exclamation-circle" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.exposureIncidents' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/safety-incidents" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-shield" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.safetyIncidents' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.workforcePlanningAnalytics' | translate }}</span>
      <a class="hr-nav__link" routerLink="/staffing-standards" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sliders-h" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.staffingStandards' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/workload-assessments" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-chart-bar" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workloadAssessments' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-planning" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-map" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workforcePlanning' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-operations" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-th-large" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workforceOperations' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-costing" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calculator" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workforceCosting' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/employee" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.employeeReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/workforce" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-users" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.workforceReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/credentialing" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file-check" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.credentialingReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/attendance" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calendar" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.attendanceReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/roster" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-table" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.rosterReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/leave" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-file" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.leaveReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/payroll" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-chart-pie" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.payrollReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/performance" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-chart-line" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.performanceReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/training" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-graduation-cap" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.trainingReports' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/executive" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-gauge" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.executiveHrDashboard' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/clinical-workforce" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-heart-fill" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.clinicalWorkforceDashboard' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/payroll" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-money-bill" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.payrollDashboard' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/compliance" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-shield" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.complianceDashboard' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/compliance-exceptions" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-exclamation-triangle" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.complianceExceptions' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/hr-calendar" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-calendar" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.hrCalendar' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/predictive-analytics" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-sparkles" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.predictiveAnalytics' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/kpi-dictionary" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-book" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.kpiDictionary' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/integration-hub" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-share-alt" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.integrationHub' | translate }}</span>
      </a>

      <span class="hr-nav__group-title">{{ 'navGroup.hrServiceDesk' | translate }}</span>
      <a class="hr-nav__link" routerLink="/hr-tickets" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-ticket" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.tickets' | translate }}</span>
      </a>
      <a class="hr-nav__link" routerLink="/employee-assets" routerLinkActive="hr-nav__link--active">
        <i class="hr-nav__icon pi pi-desktop" aria-hidden="true"></i>
        <span class="hr-nav__label">{{ 'nav.employeeAssets' | translate }}</span>
      </a>

      @if (showBusinessRulesManage()) {
        <span class="hr-nav__group-title">{{ 'navGroup.automation' | translate }}</span>
        <a class="hr-nav__link" routerLink="/business-rules" routerLinkActive="hr-nav__link--active">
          <i class="hr-nav__icon pi pi-list-check" aria-hidden="true"></i>
          <span class="hr-nav__label">{{ 'nav.businessRules' | translate }}</span>
        </a>
      }
    </nav>
  `,
  styleUrl: './hr-nav.component.scss',
})
export class HrNavComponent {
  private readonly authService = inject(AuthService);

  protected readonly showEssAccess = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).includes('hr:ess:access'),
  );

  protected readonly showBusinessRulesManage = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).includes('hr:business-rules:manage'),
  );
}
