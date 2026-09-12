import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/replenishment`; loaded by app.routes only when the user goes there. */
export const REPLENISHMENT_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:parlevels:read' },
    loadComponent: () =>
      import('../replenishment/replenishment.page').then(
        (m) => m.ReplenishmentPage,
      ),
  },
];
