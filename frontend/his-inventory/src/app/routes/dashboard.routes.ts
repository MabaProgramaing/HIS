import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/dashboard`; loaded by app.routes only when the user goes there. */
export const DASHBOARD_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:dashboard:read' },
    loadComponent: () =>
      import('../dashboard/dashboard.page').then((m) => m.DashboardPage),
  },
];
