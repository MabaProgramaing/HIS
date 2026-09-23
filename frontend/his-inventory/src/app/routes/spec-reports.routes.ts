import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/spec-reports`; loaded by app.routes only when the user goes there. */
export const SPEC_REPORTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:reports:read' },
    loadComponent: () =>
      import('../spec-reports/spec-reports.page').then(
        (m) => m.SpecReportsPage,
      ),
  },
];
