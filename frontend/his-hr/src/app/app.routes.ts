import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:hr' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'organizations' },

      {
        path: 'organizations',
        loadComponent: () => import('./organizations/organization-list.page').then((m) => m.OrganizationListPage),
      },
      {
        path: 'organizations/new',
        loadComponent: () => import('./organizations/organization-form.page').then((m) => m.OrganizationFormPage),
      },
      {
        path: 'organizations/:id',
        loadComponent: () => import('./organizations/organization-form.page').then((m) => m.OrganizationFormPage),
      },

      { path: 'facilities', loadComponent: () => import('./facilities/facility-list.page').then((m) => m.FacilityListPage) },
      { path: 'facilities/new', loadComponent: () => import('./facilities/facility-form.page').then((m) => m.FacilityFormPage) },
      { path: 'facilities/:id', loadComponent: () => import('./facilities/facility-form.page').then((m) => m.FacilityFormPage) },

      { path: 'org-units', loadComponent: () => import('./org-units/org-unit-list.page').then((m) => m.OrgUnitListPage) },
      { path: 'org-units/new', loadComponent: () => import('./org-units/org-unit-form.page').then((m) => m.OrgUnitFormPage) },
      { path: 'org-units/:id', loadComponent: () => import('./org-units/org-unit-form.page').then((m) => m.OrgUnitFormPage) },

      { path: 'staff-directory', loadComponent: () => import('./staff-directory/staff-directory.page').then((m) => m.StaffDirectoryPage) },

      { path: 'hr-request-types', loadComponent: () => import('./hr-request-types/hr-request-types.page').then((m) => m.HrRequestTypesPage) },
      { path: 'bulk-import', loadComponent: () => import('./bulk-import/bulk-import.page').then((m) => m.BulkImportPage) },
      { path: 'record-retention', loadComponent: () => import('./record-retention/record-retention.page').then((m) => m.RecordRetentionPage) },

      {
        path: 'cost-centers',
        loadComponent: () => import('./cost-centers/cost-center-list.page').then((m) => m.CostCenterListPage),
      },
      {
        path: 'cost-centers/new',
        loadComponent: () => import('./cost-centers/cost-center-form.page').then((m) => m.CostCenterFormPage),
      },
      {
        path: 'cost-centers/:id',
        loadComponent: () => import('./cost-centers/cost-center-form.page').then((m) => m.CostCenterFormPage),
      },

      {
        path: 'job-master-data',
        loadComponent: () => import('./job-master-data/job-master-data.page').then((m) => m.JobMasterDataPage),
      },

      {
        path: 'multi-hospital-settings',
        loadComponent: () =>
          import('./multi-hospital-settings/multi-hospital-settings.page').then((m) => m.MultiHospitalSettingsPage),
      },

      { path: 'jobs', loadComponent: () => import('./jobs/job-list.page').then((m) => m.JobListPage) },
      { path: 'jobs/new', loadComponent: () => import('./jobs/job-form.page').then((m) => m.JobFormPage) },
      { path: 'jobs/:id', loadComponent: () => import('./jobs/job-form.page').then((m) => m.JobFormPage) },

      {
        path: 'workforce-establishments',
        loadComponent: () =>
          import('./workforce-establishments/workforce-establishment-list.page').then((m) => m.WorkforceEstablishmentListPage),
      },
      {
        path: 'workforce-establishments/new',
        loadComponent: () =>
          import('./workforce-establishments/workforce-establishment-form.page').then((m) => m.WorkforceEstablishmentFormPage),
      },
      {
        path: 'workforce-establishments/:id',
        loadComponent: () =>
          import('./workforce-establishments/workforce-establishment-form.page').then((m) => m.WorkforceEstablishmentFormPage),
      },

      { path: 'positions', loadComponent: () => import('./positions/position-list.page').then((m) => m.PositionListPage) },
      { path: 'positions/new', loadComponent: () => import('./positions/position-form.page').then((m) => m.PositionFormPage) },
      { path: 'positions/:id', loadComponent: () => import('./positions/position-form.page').then((m) => m.PositionFormPage) },

      { path: 'employees', loadComponent: () => import('./employees/employee-list.page').then((m) => m.EmployeeListPage) },
      { path: 'employees/new', loadComponent: () => import('./employees/employee-hire.page').then((m) => m.EmployeeHirePage) },
      {
        path: 'employees/:id/rehire',
        loadComponent: () => import('./employees/employee-rehire.page').then((m) => m.EmployeeRehirePage),
      },
      { path: 'employees/:id', loadComponent: () => import('./employees/employee-detail.page').then((m) => m.EmployeeDetailPage) },

      {
        path: 'work-authorizations',
        loadComponent: () => import('./work-authorizations/work-authorization-list.page').then((m) => m.WorkAuthorizationListPage),
      },
      {
        path: 'work-authorizations/new',
        loadComponent: () => import('./work-authorizations/work-authorization-form.page').then((m) => m.WorkAuthorizationFormPage),
      },
      {
        path: 'work-authorizations/:id',
        loadComponent: () => import('./work-authorizations/work-authorization-form.page').then((m) => m.WorkAuthorizationFormPage),
      },

      { path: 'contracts', loadComponent: () => import('./contracts/contract-list.page').then((m) => m.ContractListPage) },
      { path: 'contracts/new', loadComponent: () => import('./contracts/contract-form.page').then((m) => m.ContractFormPage) },
      { path: 'contracts/:id', loadComponent: () => import('./contracts/contract-form.page').then((m) => m.ContractFormPage) },

      { path: 'onboarding', loadComponent: () => import('./onboarding/onboarding.page').then((m) => m.OnboardingPage) },
      {
        path: 'onboarding/templates/new',
        loadComponent: () => import('./onboarding/onboarding-template-form.page').then((m) => m.OnboardingTemplateFormPage),
      },
      {
        path: 'onboarding/templates/:id',
        loadComponent: () => import('./onboarding/onboarding-template-form.page').then((m) => m.OnboardingTemplateFormPage),
      },
      {
        path: 'onboarding/instances/:id',
        loadComponent: () => import('./onboarding/onboarding-instance-detail.page').then((m) => m.OnboardingInstanceDetailPage),
      },

      { path: 'probation', loadComponent: () => import('./probation/probation-list.page').then((m) => m.ProbationListPage) },
      { path: 'probation/:id', loadComponent: () => import('./probation/probation-detail.page').then((m) => m.ProbationDetailPage) },

      { path: 'documents', loadComponent: () => import('./documents/employee-documents.page').then((m) => m.EmployeeDocumentsPage) },
      {
        path: 'policy-documents',
        loadComponent: () => import('./policy-documents/policy-documents.page').then((m) => m.PolicyDocumentsPage),
      },

      { path: 'letters', loadComponent: () => import('./letters/letters.page').then((m) => m.LettersPage) },

      {
        path: 'offboarding-cases',
        loadComponent: () => import('./offboarding-cases/offboarding-cases.page').then((m) => m.OffboardingCasesPage),
      },
      {
        path: 'offboarding-cases/:id',
        loadComponent: () => import('./offboarding-cases/offboarding-case-detail.page').then((m) => m.OffboardingCaseDetailPage),
      },
      {
        path: 'resignation-requests',
        loadComponent: () => import('./resignation-requests/resignation-requests.page').then((m) => m.ResignationRequestsPage),
      },

      { path: 'requisitions', loadComponent: () => import('./requisitions/requisition-list.page').then((m) => m.RequisitionListPage) },
      {
        path: 'requisitions/new',
        loadComponent: () => import('./requisitions/requisition-form.page').then((m) => m.RequisitionFormPage),
      },
      {
        path: 'requisitions/:id',
        loadComponent: () => import('./requisitions/requisition-form.page').then((m) => m.RequisitionFormPage),
      },

      { path: 'candidates', loadComponent: () => import('./candidates/candidate-list.page').then((m) => m.CandidateListPage) },
      { path: 'candidates/new', loadComponent: () => import('./candidates/candidate-form.page').then((m) => m.CandidateFormPage) },
      { path: 'candidates/:id', loadComponent: () => import('./candidates/candidate-form.page').then((m) => m.CandidateFormPage) },

      { path: 'applications', loadComponent: () => import('./applications/application-list.page').then((m) => m.ApplicationListPage) },
      {
        path: 'applications/comparison',
        loadComponent: () => import('./applications/application-comparison.page').then((m) => m.ApplicationComparisonPage),
      },
      {
        path: 'applications/:id',
        loadComponent: () => import('./applications/application-detail.page').then((m) => m.ApplicationDetailPage),
      },

      { path: 'credentials', loadComponent: () => import('./credentials/credential-list.page').then((m) => m.CredentialListPage) },
      { path: 'credentials/new', loadComponent: () => import('./credentials/credential-form.page').then((m) => m.CredentialFormPage) },
      { path: 'credentials/:id', loadComponent: () => import('./credentials/credential-form.page').then((m) => m.CredentialFormPage) },

      { path: 'privileges', loadComponent: () => import('./privileges/privileges.page').then((m) => m.PrivilegesPage) },
      {
        path: 'privileges/requests/:id',
        loadComponent: () => import('./privileges/privilege-request-detail.page').then((m) => m.PrivilegeRequestDetailPage),
      },

      { path: 'committees', loadComponent: () => import('./committees/committee-list.page').then((m) => m.CommitteeListPage) },
      {
        path: 'committees/meetings/:meetingId',
        loadComponent: () => import('./committees/committee-meeting-detail.page').then((m) => m.CommitteeMeetingDetailPage),
      },
      { path: 'committees/:id', loadComponent: () => import('./committees/committee-detail.page').then((m) => m.CommitteeDetailPage) },

      { path: 'oppe', loadComponent: () => import('./oppe/oppe.page').then((m) => m.OppePage) },
      { path: 'fppe', loadComponent: () => import('./fppe/fppe.page').then((m) => m.FppePage) },

      {
        path: 'job-descriptions',
        loadComponent: () => import('./job-descriptions/job-descriptions.page').then((m) => m.JobDescriptionsPage),
      },

      { path: 'competencies', loadComponent: () => import('./competencies/competencies.page').then((m) => m.CompetenciesPage) },

      { path: 'shifts', loadComponent: () => import('./shifts/shifts.page').then((m) => m.ShiftsPage) },

      {
        path: 'public-holidays',
        loadComponent: () => import('./public-holidays/public-holidays.page').then((m) => m.PublicHolidaysPage),
      },

      {
        path: 'biometric-devices',
        loadComponent: () => import('./biometric-devices/biometric-device-list.page').then((m) => m.BiometricDeviceListPage),
      },
      {
        path: 'biometric-devices/new',
        loadComponent: () => import('./biometric-devices/biometric-device-form.page').then((m) => m.BiometricDeviceFormPage),
      },
      {
        path: 'biometric-devices/:id',
        loadComponent: () => import('./biometric-devices/biometric-device-form.page').then((m) => m.BiometricDeviceFormPage),
      },

      { path: 'attendance', loadComponent: () => import('./attendance/attendance.page').then((m) => m.AttendancePage) },

      {
        path: 'attendance-adjustments',
        loadComponent: () => import('./attendance-adjustments/attendance-adjustments.page').then((m) => m.AttendanceAdjustmentsPage),
      },
      {
        path: 'attendance-adjustments/:id',
        loadComponent: () =>
          import('./attendance-adjustments/attendance-adjustment-detail.page').then((m) => m.AttendanceAdjustmentDetailPage),
      },

      {
        path: 'attendance-periods',
        loadComponent: () => import('./attendance-periods/attendance-periods.page').then((m) => m.AttendancePeriodsPage),
      },
      {
        path: 'attendance-periods/:id',
        loadComponent: () =>
          import('./attendance-periods/attendance-period-detail.page').then((m) => m.AttendancePeriodDetailPage),
      },

      {
        path: 'roster-requirements',
        loadComponent: () => import('./rostering/roster-requirements.page').then((m) => m.RosterRequirementsPage),
      },
      { path: 'roster-periods', loadComponent: () => import('./rostering/roster-periods.page').then((m) => m.RosterPeriodsPage) },
      {
        path: 'roster-periods/:id',
        loadComponent: () => import('./rostering/roster-period-detail.page').then((m) => m.RosterPeriodDetailPage),
      },

      {
        path: 'shift-marketplace',
        loadComponent: () => import('./shift-marketplace/shift-marketplace.page').then((m) => m.ShiftMarketplacePage),
      },

      { path: 'on-call', loadComponent: () => import('./on-call/on-call.page').then((m) => m.OnCallPage) },
      { path: 'call-back', loadComponent: () => import('./call-back/call-back.page').then((m) => m.CallBackPage) },
      { path: 'overtime', loadComponent: () => import('./overtime/overtime.page').then((m) => m.OvertimePage) },

      { path: 'leave-config', loadComponent: () => import('./leave-config/leave-config.page').then((m) => m.LeaveConfigPage) },
      { path: 'leave-requests', loadComponent: () => import('./leave-requests/leave-requests.page').then((m) => m.LeaveRequestsPage) },
      {
        path: 'leave-requests/:id',
        loadComponent: () => import('./leave-requests/leave-request-detail.page').then((m) => m.LeaveRequestDetailPage),
      },
      { path: 'leave-balances', loadComponent: () => import('./leave-balances/leave-balances.page').then((m) => m.LeaveBalancesPage) },
      { path: 'absences', loadComponent: () => import('./absences/absences.page').then((m) => m.AbsencesPage) },

      {
        path: 'payroll-components',
        loadComponent: () => import('./payroll-components/payroll-components.page').then((m) => m.PayrollComponentsPage),
      },
      { path: 'payroll-runs', loadComponent: () => import('./payroll-runs/payroll-runs.page').then((m) => m.PayrollRunsPage) },
      {
        path: 'payroll-runs/:id',
        loadComponent: () => import('./payroll-runs/payroll-run-detail.page').then((m) => m.PayrollRunDetailPage),
      },
      { path: 'payslips', loadComponent: () => import('./payslips/payslips.page').then((m) => m.PayslipsPage) },
      { path: 'payslips/:id', loadComponent: () => import('./payslips/payslip-detail.page').then((m) => m.PayslipDetailPage) },
      {
        path: 'payroll-bank-payments',
        loadComponent: () => import('./payroll-bank-payments/payroll-bank-payments.page').then((m) => m.PayrollBankPaymentsPage),
      },
      {
        path: 'payroll-bank-payments/:id',
        loadComponent: () =>
          import('./payroll-bank-payments/payroll-bank-payment-detail.page').then((m) => m.PayrollBankPaymentDetailPage),
      },
      {
        path: 'payroll-accounting',
        loadComponent: () => import('./payroll-accounting/payroll-accounting.page').then((m) => m.PayrollAccountingPage),
      },

      {
        path: 'salary-structures',
        loadComponent: () => import('./salary-structures/salary-structures.page').then((m) => m.SalaryStructuresPage),
      },
      {
        path: 'compensation-requests',
        loadComponent: () => import('./compensation-requests/compensation-requests.page').then((m) => m.CompensationRequestsPage),
      },
      {
        path: 'compensation-requests/:id',
        loadComponent: () =>
          import('./compensation-requests/compensation-request-detail.page').then((m) => m.CompensationRequestDetailPage),
      },
      {
        path: 'employee-dependents',
        loadComponent: () => import('./employee-dependents/employee-dependents.page').then((m) => m.EmployeeDependentsPage),
      },
      { path: 'benefits', loadComponent: () => import('./benefits/benefits.page').then((m) => m.BenefitsPage) },
      { path: 'insurance', loadComponent: () => import('./insurance/insurance.page').then((m) => m.InsurancePage) },
      { path: 'loans', loadComponent: () => import('./loans/loans.page').then((m) => m.LoansPage) },
      { path: 'loans/:id', loadComponent: () => import('./loans/loan-detail.page').then((m) => m.LoanDetailPage) },
      {
        path: 'expense-claims',
        loadComponent: () => import('./expense-claims/expense-claims.page').then((m) => m.ExpenseClaimsPage),
      },
      {
        path: 'expense-claims/:id',
        loadComponent: () => import('./expense-claims/expense-claim-detail.page').then((m) => m.ExpenseClaimDetailPage),
      },

      {
        path: 'performance-review-cycles',
        loadComponent: () => import('./performance-review-cycles/performance-review-cycles.page').then((m) => m.PerformanceReviewCyclesPage),
      },
      {
        path: 'performance-reviews',
        loadComponent: () => import('./performance-reviews/performance-reviews.page').then((m) => m.PerformanceReviewsPage),
      },
      {
        path: 'performance-reviews/:id',
        loadComponent: () => import('./performance-reviews/performance-review-detail.page').then((m) => m.PerformanceReviewDetailPage),
      },
      { path: 'goals', loadComponent: () => import('./goals/goals.page').then((m) => m.GoalsPage) },
      { path: 'goals/:id', loadComponent: () => import('./goals/goal-detail.page').then((m) => m.GoalDetailPage) },
      {
        path: 'calibration-sessions',
        loadComponent: () => import('./calibration-sessions/calibration-sessions.page').then((m) => m.CalibrationSessionsPage),
      },
      {
        path: 'calibration-sessions/:id',
        loadComponent: () => import('./calibration-sessions/calibration-session-detail.page').then((m) => m.CalibrationSessionDetailPage),
      },
      {
        path: 'performance-improvement-plans',
        loadComponent: () =>
          import('./performance-improvement-plans/performance-improvement-plans.page').then((m) => m.PerformanceImprovementPlansPage),
      },
      {
        path: 'performance-improvement-plans/:id',
        loadComponent: () =>
          import('./performance-improvement-plans/performance-improvement-plan-detail.page').then((m) => m.PerformanceImprovementPlanDetailPage),
      },
      { path: 'training', loadComponent: () => import('./training/training.page').then((m) => m.TrainingPage) },

      { path: 'surveys', loadComponent: () => import('./surveys/survey-list.page').then((m) => m.SurveyListPage) },
      { path: 'surveys/new', loadComponent: () => import('./surveys/survey-form.page').then((m) => m.SurveyFormPage) },
      { path: 'surveys/:id', loadComponent: () => import('./surveys/survey-detail.page').then((m) => m.SurveyDetailPage) },
      {
        path: 'career-development',
        loadComponent: () => import('./career-development/career-development.page').then((m) => m.CareerDevelopmentPage),
      },
      {
        path: 'career-development/:id',
        loadComponent: () => import('./career-development/career-development-detail.page').then((m) => m.CareerDevelopmentDetailPage),
      },
      {
        path: 'succession-plans',
        loadComponent: () => import('./succession-plans/succession-plans.page').then((m) => m.SuccessionPlansPage),
      },
      {
        path: 'succession-plans/:id',
        loadComponent: () => import('./succession-plans/succession-plan-detail.page').then((m) => m.SuccessionPlanDetailPage),
      },
      { path: 'talent-pool', loadComponent: () => import('./succession-plans/talent-pool.page').then((m) => m.TalentPoolPage) },
      { path: 'promotions', loadComponent: () => import('./promotions/promotions.page').then((m) => m.PromotionsPage) },

      {
        path: 'disciplinary-cases',
        loadComponent: () => import('./disciplinary-cases/disciplinary-cases.page').then((m) => m.DisciplinaryCasesPage),
      },
      {
        path: 'disciplinary-cases/:id',
        loadComponent: () => import('./disciplinary-cases/disciplinary-case-detail.page').then((m) => m.DisciplinaryCaseDetailPage),
      },
      { path: 'grievances', loadComponent: () => import('./grievances/grievances.page').then((m) => m.GrievancesPage) },
      {
        path: 'grievances/:id',
        loadComponent: () => import('./grievances/grievance-detail.page').then((m) => m.GrievanceDetailPage),
      },
      {
        path: 'occupational-health',
        loadComponent: () => import('./occupational-health/occupational-health.page').then((m) => m.OccupationalHealthPage),
      },
      { path: 'vaccinations', loadComponent: () => import('./vaccinations/vaccinations.page').then((m) => m.VaccinationsPage) },
      {
        path: 'exposure-incidents',
        loadComponent: () => import('./exposure-incidents/exposure-incidents.page').then((m) => m.ExposureIncidentsPage),
      },
      {
        path: 'exposure-incidents/:id',
        loadComponent: () => import('./exposure-incidents/exposure-incident-detail.page').then((m) => m.ExposureIncidentDetailPage),
      },
      {
        path: 'safety-incidents',
        loadComponent: () => import('./safety-incidents/safety-incidents.page').then((m) => m.SafetyIncidentsPage),
      },
      {
        path: 'safety-incidents/:id',
        loadComponent: () => import('./safety-incidents/safety-incident-detail.page').then((m) => m.SafetyIncidentDetailPage),
      },

      {
        path: 'staffing-standards',
        loadComponent: () => import('./staffing-standards/staffing-standard-list.page').then((m) => m.StaffingStandardListPage),
      },
      {
        path: 'staffing-standards/new',
        loadComponent: () => import('./staffing-standards/staffing-standard-form.page').then((m) => m.StaffingStandardFormPage),
      },
      {
        path: 'staffing-standards/:id',
        loadComponent: () => import('./staffing-standards/staffing-standard-form.page').then((m) => m.StaffingStandardFormPage),
      },

      {
        path: 'workload-assessments',
        loadComponent: () => import('./workload-assessments/workload-assessment-list.page').then((m) => m.WorkloadAssessmentListPage),
      },
      {
        path: 'workload-assessments/new',
        loadComponent: () => import('./workload-assessments/workload-assessment-form.page').then((m) => m.WorkloadAssessmentFormPage),
      },
      {
        path: 'workload-assessments/:id/required-staffing',
        loadComponent: () => import('./workload-assessments/required-staffing-detail.page').then((m) => m.RequiredStaffingDetailPage),
      },
      {
        path: 'workload-assessments/:id',
        loadComponent: () => import('./workload-assessments/workload-assessment-form.page').then((m) => m.WorkloadAssessmentFormPage),
      },

      {
        path: 'workforce-planning',
        loadComponent: () => import('./workforce-planning/workforce-planning.page').then((m) => m.WorkforcePlanningPage),
      },
      {
        path: 'workforce-operations',
        loadComponent: () => import('./workforce-operations/workforce-operations.page').then((m) => m.WorkforceOperationsPage),
      },
      {
        path: 'workforce-costing',
        loadComponent: () => import('./workforce-costing/workforce-costing.page').then((m) => m.WorkforceCostingPage),
      },

      {
        path: 'reports/employee',
        loadComponent: () => import('./reports/employee-report.page').then((m) => m.EmployeeReportPage),
      },
      {
        path: 'reports/workforce',
        loadComponent: () => import('./reports/workforce-report.page').then((m) => m.WorkforceReportPage),
      },
      {
        path: 'reports/credentialing',
        loadComponent: () => import('./reports/credentialing-report.page').then((m) => m.CredentialingReportPage),
      },
      {
        path: 'reports/attendance',
        loadComponent: () => import('./reports/attendance-report.page').then((m) => m.AttendanceReportPage),
      },
      {
        path: 'reports/roster',
        loadComponent: () => import('./reports/roster-report.page').then((m) => m.RosterReportPage),
      },
      {
        path: 'reports/leave',
        loadComponent: () => import('./reports/leave-report.page').then((m) => m.LeaveReportPage),
      },
      {
        path: 'reports/payroll',
        loadComponent: () => import('./reports/payroll-report.page').then((m) => m.PayrollReportPage),
      },
      {
        path: 'reports/performance',
        loadComponent: () => import('./reports/performance-report.page').then((m) => m.PerformanceReportPage),
      },
      {
        path: 'reports/training',
        loadComponent: () => import('./reports/training-report.page').then((m) => m.TrainingReportPage),
      },

      {
        path: 'dashboards/executive',
        loadComponent: () => import('./dashboards/executive-hr-dashboard.page').then((m) => m.ExecutiveHrDashboardPage),
      },
      {
        path: 'dashboards/clinical-workforce',
        loadComponent: () => import('./dashboards/clinical-workforce-dashboard.page').then((m) => m.ClinicalWorkforceDashboardPage),
      },
      {
        path: 'dashboards/payroll',
        loadComponent: () => import('./dashboards/payroll-dashboard.page').then((m) => m.PayrollDashboardPage),
      },
      {
        path: 'dashboards/compliance',
        loadComponent: () => import('./dashboards/compliance-dashboard.page').then((m) => m.ComplianceDashboardPage),
      },

      {
        path: 'compliance-exceptions',
        loadComponent: () => import('./compliance-exceptions/compliance-exceptions.page').then((m) => m.ComplianceExceptionsPage),
      },

      {
        path: 'hr-calendar',
        loadComponent: () => import('./hr-calendar/hr-calendar.page').then((m) => m.HrCalendarPage),
      },

      {
        path: 'predictive-analytics',
        loadComponent: () => import('./predictive-analytics/predictive-analytics.page').then((m) => m.PredictiveAnalyticsPage),
      },

      {
        path: 'kpi-dictionary',
        loadComponent: () => import('./kpi-dictionary/kpi-dictionary.page').then((m) => m.KpiDictionaryPage),
      },

      {
        path: 'integration-hub',
        loadComponent: () => import('./integration-hub/integration-hub.page').then((m) => m.IntegrationHubPage),
      },

      { path: 'ess', loadComponent: () => import('./ess/ess.page').then((m) => m.EssPage) },
      { path: 'mss', loadComponent: () => import('./mss/mss.page').then((m) => m.MssPage) },

      {
        path: 'business-rules',
        loadComponent: () => import('./business-rules/business-rule-list.page').then((m) => m.BusinessRuleListPage),
      },
      {
        path: 'business-rules/new',
        loadComponent: () => import('./business-rules/business-rule-form.page').then((m) => m.BusinessRuleFormPage),
      },
      {
        path: 'business-rules/:id',
        loadComponent: () => import('./business-rules/business-rule-form.page').then((m) => m.BusinessRuleFormPage),
      },

      { path: 'notifications', loadComponent: () => import('./notifications/notifications.page').then((m) => m.NotificationsPage) },

      { path: 'hr-tickets', loadComponent: () => import('./hr-tickets/hr-tickets.page').then((m) => m.HrTicketsPage) },
      {
        path: 'hr-tickets/:id',
        loadComponent: () => import('./hr-tickets/hr-ticket-detail.page').then((m) => m.HrTicketDetailPage),
      },

      {
        path: 'employee-assets',
        loadComponent: () => import('./employee-assets/employee-assets.page').then((m) => m.EmployeeAssetsPage),
      },
    ],
  },
];
