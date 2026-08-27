import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:emr' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'patients' },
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
        path: 'pending-referrals',
        loadComponent: () => import('./referrals/pending-referrals.page').then((m) => m.PendingReferralsPage),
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
        path: 'reference-data',
        loadComponent: () => import('./clinical-reference/reference-data.page').then((m) => m.ReferenceDataPage),
      },
      {
        path: 'note-templates',
        loadComponent: () => import('./clinical-note-templates/note-templates.page').then((m) => m.NoteTemplatesPage),
      },
    ],
  },
];
