import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/quarantine`; loaded by app.routes only when the user goes there. */
export const QUARANTINE_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:inspect:read' },
    loadComponent: () =>
      import('../quality/quarantine.page').then((m) => m.QuarantinePage),
  },
];
