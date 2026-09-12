import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/returns`; loaded by app.routes only when the user goes there. */
export const RETURNS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:returns:read' },
    loadComponent: () =>
      import('../returns/return-list.page').then((m) => m.ReturnListPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:returns:read' },
    loadComponent: () =>
      import('../returns/return-detail.page').then((m) => m.ReturnDetailPage),
  },
];
