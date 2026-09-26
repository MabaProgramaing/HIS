import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/consumption-report`; loaded by app.routes only when the user goes there. */
export const CONSUMPTION_REPORT_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:patient-consumption:read' },
    loadComponent: () =>
      import('../traceability/consumption-report.page').then(
        (m) => m.ConsumptionReportPage,
      ),
  },
];
