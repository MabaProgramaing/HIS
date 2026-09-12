import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/analytics`; loaded by app.routes only when the user goes there. */
export const ANALYTICS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:analytics:read' },
    loadComponent: () => import('../analytics/kpi.page').then((m) => m.KpiPage),
  },
];
