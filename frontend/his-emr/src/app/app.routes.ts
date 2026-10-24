import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:emr' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', loadComponent: () => import('./dashboard/emr-dashboard.page').then((m) => m.EmrDashboardPage) },
      {
        path: 'open-encounters',
        loadComponent: () => import('./encounters/encounter-board.page').then((m) => m.EncounterBoardPage),
      },
      {
        path: 'active-alerts',
        loadComponent: () => import('./clinical-alerts/active-alerts.page').then((m) => m.ActiveAlertsPage),
      },
      {
        path: 'critical-labs',
        loadComponent: () => import('./laboratory-results/critical-labs.page').then((m) => m.CriticalLabsPage),
      },
      {
        path: 'ward-board',
        loadComponent: () => import('./adt/inpatient-census.page').then((m) => m.InpatientCensusPage),
      },
      {
        path: 'unsigned-notes',
        loadComponent: () => import('./clinical-notes/unsigned-notes.page').then((m) => m.UnsignedNotesPage),
      },
      {
        path: 'pending-consultations',
        loadComponent: () =>
          import('./consultations/pending-consultations.page').then((m) => m.PendingConsultationsPage),
      },
      {
        path: 'draft-discharge-summaries',
        loadComponent: () =>
          import('./discharge-summaries/draft-discharge-summaries.page').then((m) => m.DraftDischargeSummariesPage),
      },
      {
        path: 'medications-due',
        loadComponent: () => import('./medication-administrations/due-medications.page').then((m) => m.DueMedicationsPage),
      },
      {
        path: 'pending-referrals',
        loadComponent: () => import('./referrals/pending-referrals.page').then((m) => m.PendingReferralsPage),
      },
      { path: 'new-visit', loadComponent: () => import('./encounters/new-visit.page').then((m) => m.NewVisitPage) },
      { path: 'reports', loadComponent: () => import('./reports/emr-reports.page').then((m) => m.EmrReportsPage) },
      {
        path: 'calendar',
        loadComponent: () => import('./calendar/follow-up-calendar.page').then((m) => m.FollowUpCalendarPage),
      },
      {
        path: 'appointments',
        loadComponent: () => import('./appointments/appointments-board.page').then((m) => m.AppointmentsBoardPage),
      },
      {
        path: 'appointments/book',
        loadComponent: () => import('./appointments/book-appointment.page').then((m) => m.BookAppointmentPage),
      },
      {
        path: 'service-prices',
        loadComponent: () => import('./patient-billing/service-prices.page').then((m) => m.ServicePricesPage),
      },
      {
        path: 'insurance-payers',
        loadComponent: () => import('./patient-billing/insurance-payers.page').then((m) => m.InsurancePayersPage),
      },
      {
        path: 'insurance-claims',
        loadComponent: () => import('./patient-billing/insurance-claims.page').then((m) => m.InsuranceClaimsPage),
      },
      {
        path: 'nursing-tasks',
        loadComponent: () => import('./nursing-tasks/ward-nursing-worklist.page').then((m) => m.WardNursingWorklistPage),
      },
      {
        path: 'outcome-instruments',
        loadComponent: () => import('./outcome-measures/outcome-instruments.page').then((m) => m.OutcomeInstrumentsPage),
      },
      {
        path: 'nursing-task-settings',
        loadComponent: () => import('./nursing-tasks/nursing-task-settings.page').then((m) => m.NursingTaskSettingsPage),
      },
      { path: 'queue', loadComponent: () => import('./queue/clinic-queue.page').then((m) => m.ClinicQueuePage) },
      { path: 'queue-display', loadComponent: () => import('./queue/queue-display.page').then((m) => m.QueueDisplayPage) },
      {
        path: 'appointment-reminders',
        loadComponent: () => import('./appointments/reminder-settings.page').then((m) => m.ReminderSettingsPage),
      },
      {
        path: 'clinic-schedules',
        loadComponent: () => import('./appointments/clinic-schedules.page').then((m) => m.ClinicSchedulesPage),
      },
      { path: 'patients', loadComponent: () => import('./patients/patient-list.page').then((m) => m.PatientListPage) },
      { path: 'patients/new', loadComponent: () => import('./patients/patient-form.page').then((m) => m.PatientFormPage) },
      {
        path: 'patients/:id/edit',
        loadComponent: () => import('./patients/patient-form.page').then((m) => m.PatientFormPage),
      },
      { path: 'patients/:id', loadComponent: () => import('./chart/patient-chart.page').then((m) => m.PatientChartPage) },
      {
        path: 'adt-structure',
        loadComponent: () => import('./adt/adt-structure.page').then((m) => m.AdtStructurePage),
      },
      {
        path: 'pacs-settings',
        loadComponent: () => import('./clinical-reference/pacs-settings.page').then((m) => m.PacsSettingsPage),
      },
      {
        path: 'growth-references',
        loadComponent: () => import('./clinical-reference/growth-references.page').then((m) => m.GrowthReferencesPage),
      },
      {
        path: 'early-warning-bands',
        loadComponent: () => import('./clinical-reference/early-warning-bands.page').then((m) => m.EarlyWarningBandsPage),
      },
      {
        path: 'reference-data',
        loadComponent: () => import('./clinical-reference/reference-data.page').then((m) => m.ReferenceDataPage),
      },
      {
        path: 'hospital-map',
        canActivate: [permissionGuard],
        data: { permission: 'facility:map:read' },
        loadComponent: () => import('./facility/hospital-map.page').then((m) => m.HospitalMapPage),
      },
      {
        path: 'icu-board',
        loadComponent: () => import('./adt/icu-board.page').then((m) => m.IcuBoardPage),
      },
      {
        path: 'ed-board',
        loadComponent: () => import('./triage/ed-board.page').then((m) => m.EdBoardPage),
      },
      {
        path: 'handover',
        loadComponent: () => import('./handover/handover-board.page').then((m) => m.HandoverBoardPage),
      },
      {
        path: 'decision-support',
        loadComponent: () => import('./decision-support/decision-support.page').then((m) => m.DecisionSupportPage),
      },
      {
        path: 'patient-merges',
        loadComponent: () => import('./patients/patient-merges.page').then((m) => m.PatientMergesPage),
      },
      {
        path: 'record-corrections',
        loadComponent: () => import('./record-corrections/record-corrections.page').then((m) => m.RecordCorrectionsPage),
      },
      {
        path: 'theatre-list',
        loadComponent: () => import('./surgery/theatre-list.page').then((m) => m.TheatreListPage),
      },
      {
        path: 'order-sets',
        loadComponent: () => import('./order-sets/order-sets.page').then((m) => m.OrderSetsPage),
      },
      {
        path: 'note-templates',
        loadComponent: () => import('./clinical-note-templates/note-templates.page').then((m) => m.NoteTemplatesPage),
      },
    ],
  },
];
