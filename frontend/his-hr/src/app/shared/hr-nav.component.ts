import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '@greenland/his-shared';

@Component({
  selector: 'his-hr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="hr-nav">
      <span class="hr-nav__group-title">Self-Service</span>
      <a class="hr-nav__link" routerLink="/ess" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🙋</span>
        <span class="hr-nav__label">My Self-Service (ESS)</span>
      </a>
      <a class="hr-nav__link" routerLink="/mss" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧑‍💼</span>
        <span class="hr-nav__label">Manager Self-Service (MSS)</span>
      </a>
      @if (showWorkflowAccess()) {
        <a class="hr-nav__link" routerLink="/my-approvals" routerLinkActive="hr-nav__link--active">
          <span class="hr-nav__icon" aria-hidden="true">✔️</span>
          <span class="hr-nav__label">My Approvals</span>
        </a>
      }
      @if (showEssAccess()) {
        <a class="hr-nav__link" routerLink="/notifications" routerLinkActive="hr-nav__link--active">
          <span class="hr-nav__icon" aria-hidden="true">🔔</span>
          <span class="hr-nav__label">Notifications</span>
        </a>
      }

      <span class="hr-nav__group-title">Organization</span>
      <a class="hr-nav__link" routerLink="/organizations" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏢</span>
        <span class="hr-nav__label">Organizations</span>
      </a>
      <a class="hr-nav__link" routerLink="/facilities" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏥</span>
        <span class="hr-nav__label">Facilities</span>
      </a>
      <a class="hr-nav__link" routerLink="/org-units" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗂️</span>
        <span class="hr-nav__label">Org Units</span>
      </a>
      <a class="hr-nav__link" routerLink="/cost-centers" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💰</span>
        <span class="hr-nav__label">Cost Centers</span>
      </a>
      <a class="hr-nav__link" routerLink="/multi-hospital-settings" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🌐</span>
        <span class="hr-nav__label">Multi-Hospital Settings</span>
      </a>

      <span class="hr-nav__group-title">Workforce</span>
      <a class="hr-nav__link" routerLink="/job-master-data" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏷️</span>
        <span class="hr-nav__label">Job Master Data</span>
      </a>
      <a class="hr-nav__link" routerLink="/jobs" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💼</span>
        <span class="hr-nav__label">Jobs</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-establishments" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📋</span>
        <span class="hr-nav__label">Workforce Plan</span>
      </a>
      <a class="hr-nav__link" routerLink="/positions" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🪑</span>
        <span class="hr-nav__label">Positions</span>
      </a>
      <a class="hr-nav__link" routerLink="/employees" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧑‍⚕️</span>
        <span class="hr-nav__label">Employees</span>
      </a>
      <a class="hr-nav__link" routerLink="/work-authorizations" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🛂</span>
        <span class="hr-nav__label">Work Authorizations</span>
      </a>

      <span class="hr-nav__group-title">Employment Lifecycle</span>
      <a class="hr-nav__link" routerLink="/contracts" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📄</span>
        <span class="hr-nav__label">Contracts</span>
      </a>
      <a class="hr-nav__link" routerLink="/onboarding" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">✅</span>
        <span class="hr-nav__label">Onboarding</span>
      </a>
      <a class="hr-nav__link" routerLink="/probation" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⏳</span>
        <span class="hr-nav__label">Probation</span>
      </a>
      <a class="hr-nav__link" routerLink="/documents" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📎</span>
        <span class="hr-nav__label">Documents</span>
      </a>
      <a class="hr-nav__link" routerLink="/policy-documents" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📋</span>
        <span class="hr-nav__label">Policy Documents</span>
      </a>
      <a class="hr-nav__link" routerLink="/letters" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">✉️</span>
        <span class="hr-nav__label">Letters</span>
      </a>
      <a class="hr-nav__link" routerLink="/offboarding-cases" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🚪</span>
        <span class="hr-nav__label">Offboarding</span>
      </a>

      <span class="hr-nav__group-title">Recruitment</span>
      <a class="hr-nav__link" routerLink="/requisitions" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📢</span>
        <span class="hr-nav__label">Requisitions</span>
      </a>
      <a class="hr-nav__link" routerLink="/candidates" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧑‍💼</span>
        <span class="hr-nav__label">Candidates</span>
      </a>
      <a class="hr-nav__link" routerLink="/applications" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧭</span>
        <span class="hr-nav__label">Pipeline</span>
      </a>

      <span class="hr-nav__group-title">Credentialing</span>
      <a class="hr-nav__link" routerLink="/credentials" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🪪</span>
        <span class="hr-nav__label">Credentials</span>
      </a>
      <a class="hr-nav__link" routerLink="/privileges" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⚕️</span>
        <span class="hr-nav__label">Privileging</span>
      </a>
      <a class="hr-nav__link" routerLink="/committees" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏛️</span>
        <span class="hr-nav__label">Committees</span>
      </a>
      <a class="hr-nav__link" routerLink="/oppe" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📊</span>
        <span class="hr-nav__label">OPPE</span>
      </a>
      <a class="hr-nav__link" routerLink="/fppe" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🔎</span>
        <span class="hr-nav__label">FPPE</span>
      </a>
      <a class="hr-nav__link" routerLink="/job-descriptions" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📝</span>
        <span class="hr-nav__label">Job Descriptions</span>
      </a>
      <a class="hr-nav__link" routerLink="/competencies" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🎯</span>
        <span class="hr-nav__label">Competencies</span>
      </a>

      <span class="hr-nav__group-title">Attendance &amp; Time</span>
      <a class="hr-nav__link" routerLink="/shifts" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🕐</span>
        <span class="hr-nav__label">Shifts</span>
      </a>
      <a class="hr-nav__link" routerLink="/public-holidays" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📅</span>
        <span class="hr-nav__label">Public Holidays</span>
      </a>
      <a class="hr-nav__link" routerLink="/biometric-devices" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🖐️</span>
        <span class="hr-nav__label">Biometric Devices</span>
      </a>
      <a class="hr-nav__link" routerLink="/attendance" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗓️</span>
        <span class="hr-nav__label">Attendance</span>
      </a>
      <a class="hr-nav__link" routerLink="/attendance-adjustments" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">✏️</span>
        <span class="hr-nav__label">Attendance Adjustments</span>
      </a>

      <span class="hr-nav__group-title">Rostering</span>
      <a class="hr-nav__link" routerLink="/roster-requirements" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📐</span>
        <span class="hr-nav__label">Roster Requirements</span>
      </a>
      <a class="hr-nav__link" routerLink="/roster-periods" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗒️</span>
        <span class="hr-nav__label">Roster Periods</span>
      </a>
      <a class="hr-nav__link" routerLink="/shift-marketplace" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🔄</span>
        <span class="hr-nav__label">Shift Marketplace</span>
      </a>
      <a class="hr-nav__link" routerLink="/on-call" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📟</span>
        <span class="hr-nav__label">On-Call</span>
      </a>
      <a class="hr-nav__link" routerLink="/call-back" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🚨</span>
        <span class="hr-nav__label">Call-Back</span>
      </a>
      <a class="hr-nav__link" routerLink="/overtime" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⏱️</span>
        <span class="hr-nav__label">Overtime</span>
      </a>

      <span class="hr-nav__group-title">Leave &amp; Absence</span>
      <a class="hr-nav__link" routerLink="/leave-config" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⚙️</span>
        <span class="hr-nav__label">Leave Configuration</span>
      </a>
      <a class="hr-nav__link" routerLink="/leave-requests" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏖️</span>
        <span class="hr-nav__label">Leave Requests</span>
      </a>
      <a class="hr-nav__link" routerLink="/leave-balances" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📒</span>
        <span class="hr-nav__label">Leave Balances</span>
      </a>
      <a class="hr-nav__link" routerLink="/absences" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🚫</span>
        <span class="hr-nav__label">Absences</span>
      </a>

      <span class="hr-nav__group-title">Payroll</span>
      <a class="hr-nav__link" routerLink="/payroll-components" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💵</span>
        <span class="hr-nav__label">Payroll Components</span>
      </a>
      <a class="hr-nav__link" routerLink="/payroll-runs" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧾</span>
        <span class="hr-nav__label">Payroll Runs</span>
      </a>
      <a class="hr-nav__link" routerLink="/payslips" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📄</span>
        <span class="hr-nav__label">Payslips</span>
      </a>
      <a class="hr-nav__link" routerLink="/payroll-bank-payments" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏦</span>
        <span class="hr-nav__label">Bank Payments</span>
      </a>
      <a class="hr-nav__link" routerLink="/payroll-accounting" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📊</span>
        <span class="hr-nav__label">Accounting</span>
      </a>

      <span class="hr-nav__group-title">Compensation &amp; Benefits</span>
      <a class="hr-nav__link" routerLink="/salary-structures" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📈</span>
        <span class="hr-nav__label">Salary Structures</span>
      </a>
      <a class="hr-nav__link" routerLink="/compensation-requests" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💹</span>
        <span class="hr-nav__label">Compensation Requests</span>
      </a>
      <a class="hr-nav__link" routerLink="/employee-dependents" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">👪</span>
        <span class="hr-nav__label">Dependents</span>
      </a>
      <a class="hr-nav__link" routerLink="/benefits" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🎁</span>
        <span class="hr-nav__label">Benefits</span>
      </a>
      <a class="hr-nav__link" routerLink="/insurance" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏥</span>
        <span class="hr-nav__label">Insurance</span>
      </a>
      <a class="hr-nav__link" routerLink="/loans" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏦</span>
        <span class="hr-nav__label">Loans &amp; Advances</span>
      </a>
      <a class="hr-nav__link" routerLink="/expense-claims" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧾</span>
        <span class="hr-nav__label">Expense Claims</span>
      </a>

      <span class="hr-nav__group-title">Performance &amp; Talent</span>
      <a class="hr-nav__link" routerLink="/performance-review-cycles" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🔄</span>
        <span class="hr-nav__label">Review Cycles</span>
      </a>
      <a class="hr-nav__link" routerLink="/performance-reviews" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📝</span>
        <span class="hr-nav__label">Performance Reviews</span>
      </a>
      <a class="hr-nav__link" routerLink="/goals" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🥅</span>
        <span class="hr-nav__label">Goals</span>
      </a>
      <a class="hr-nav__link" routerLink="/calibration-sessions" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⚖️</span>
        <span class="hr-nav__label">Calibration</span>
      </a>
      <a class="hr-nav__link" routerLink="/performance-improvement-plans" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📈</span>
        <span class="hr-nav__label">Improvement Plans</span>
      </a>
      <a class="hr-nav__link" routerLink="/training" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🎓</span>
        <span class="hr-nav__label">Training</span>
      </a>
      <a class="hr-nav__link" routerLink="/surveys" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📋</span>
        <span class="hr-nav__label">Employee Surveys</span>
      </a>
      <a class="hr-nav__link" routerLink="/career-development" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧭</span>
        <span class="hr-nav__label">Career Development</span>
      </a>
      <a class="hr-nav__link" routerLink="/succession-plans" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">👑</span>
        <span class="hr-nav__label">Succession Plans</span>
      </a>
      <a class="hr-nav__link" routerLink="/talent-pool" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🌟</span>
        <span class="hr-nav__label">Talent Pool</span>
      </a>
      <a class="hr-nav__link" routerLink="/promotions" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⬆️</span>
        <span class="hr-nav__label">Promotions</span>
      </a>

      <span class="hr-nav__group-title">Employee Relations &amp; Health</span>
      <a class="hr-nav__link" routerLink="/disciplinary-cases" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">⚖️</span>
        <span class="hr-nav__label">Disciplinary Cases</span>
      </a>
      <a class="hr-nav__link" routerLink="/grievances" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📢</span>
        <span class="hr-nav__label">Grievances</span>
      </a>
      <a class="hr-nav__link" routerLink="/occupational-health" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🩺</span>
        <span class="hr-nav__label">Occupational Health</span>
      </a>
      <a class="hr-nav__link" routerLink="/vaccinations" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💉</span>
        <span class="hr-nav__label">Vaccinations</span>
      </a>
      <a class="hr-nav__link" routerLink="/exposure-incidents" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">☣️</span>
        <span class="hr-nav__label">Exposure Incidents</span>
      </a>
      <a class="hr-nav__link" routerLink="/safety-incidents" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🦺</span>
        <span class="hr-nav__label">Safety Incidents</span>
      </a>

      <span class="hr-nav__group-title">Workforce Planning &amp; Analytics</span>
      <a class="hr-nav__link" routerLink="/staffing-standards" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📐</span>
        <span class="hr-nav__label">Staffing Standards</span>
      </a>
      <a class="hr-nav__link" routerLink="/workload-assessments" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📈</span>
        <span class="hr-nav__label">Workload Assessments</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-planning" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗺️</span>
        <span class="hr-nav__label">Workforce Planning</span>
      </a>
      <a class="hr-nav__link" routerLink="/workforce-costing" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧮</span>
        <span class="hr-nav__label">Workforce Costing</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/employee" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧑‍⚕️</span>
        <span class="hr-nav__label">Employee Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/workforce" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">👥</span>
        <span class="hr-nav__label">Workforce Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/credentialing" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🪪</span>
        <span class="hr-nav__label">Credentialing Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/attendance" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗓️</span>
        <span class="hr-nav__label">Attendance Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/roster" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🗒️</span>
        <span class="hr-nav__label">Roster Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/leave" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🏖️</span>
        <span class="hr-nav__label">Leave Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/payroll" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🧾</span>
        <span class="hr-nav__label">Payroll Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/performance" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📝</span>
        <span class="hr-nav__label">Performance Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/reports/training" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🎓</span>
        <span class="hr-nav__label">Training Reports</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/executive" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📊</span>
        <span class="hr-nav__label">Executive HR Dashboard</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/clinical-workforce" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🩺</span>
        <span class="hr-nav__label">Clinical Workforce Dashboard</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/payroll" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💰</span>
        <span class="hr-nav__label">Payroll Dashboard</span>
      </a>
      <a class="hr-nav__link" routerLink="/dashboards/compliance" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🛡️</span>
        <span class="hr-nav__label">Compliance Dashboard</span>
      </a>
      <a class="hr-nav__link" routerLink="/compliance-exceptions" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📜</span>
        <span class="hr-nav__label">Compliance Exceptions</span>
      </a>
      <a class="hr-nav__link" routerLink="/hr-calendar" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">📅</span>
        <span class="hr-nav__label">HR Calendar</span>
      </a>
      <a class="hr-nav__link" routerLink="/predictive-analytics" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🔮</span>
        <span class="hr-nav__label">Predictive Analytics</span>
      </a>
      <a class="hr-nav__link" routerLink="/integration-hub" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🔌</span>
        <span class="hr-nav__label">Integration Hub</span>
      </a>

      <span class="hr-nav__group-title">HR Service Desk</span>
      <a class="hr-nav__link" routerLink="/hr-tickets" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">🎫</span>
        <span class="hr-nav__label">Tickets</span>
      </a>
      <a class="hr-nav__link" routerLink="/employee-assets" routerLinkActive="hr-nav__link--active">
        <span class="hr-nav__icon" aria-hidden="true">💻</span>
        <span class="hr-nav__label">Employee Assets</span>
      </a>

      @if (showWorkflowsManage() || showBusinessRulesManage()) {
        <span class="hr-nav__group-title">Automation</span>
        @if (showWorkflowsManage()) {
          <a class="hr-nav__link" routerLink="/workflow-definitions" routerLinkActive="hr-nav__link--active">
            <span class="hr-nav__icon" aria-hidden="true">🔀</span>
            <span class="hr-nav__label">Workflow Definitions</span>
          </a>
        }
        @if (showBusinessRulesManage()) {
          <a class="hr-nav__link" routerLink="/business-rules" routerLinkActive="hr-nav__link--active">
            <span class="hr-nav__icon" aria-hidden="true">🧮</span>
            <span class="hr-nav__label">Business Rules</span>
          </a>
        }
      }
    </nav>
  `,
  styleUrl: './hr-nav.component.scss',
})
export class HrNavComponent {
  private readonly authService = inject(AuthService);

  protected readonly showWorkflowAccess = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).includes('hr:workflows:access'),
  );

  protected readonly showEssAccess = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).includes('hr:ess:access'),
  );

  protected readonly showWorkflowsManage = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).includes('hr:workflows:manage'),
  );

  protected readonly showBusinessRulesManage = computed(() =>
    (this.authService.currentUser()?.permissions ?? []).includes('hr:business-rules:manage'),
  );
}
