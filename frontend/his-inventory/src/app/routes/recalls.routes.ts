import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/recalls`; loaded by app.routes only when the user goes there. */
export const RECALLS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:recalls:read' },
    loadComponent: () =>
      import('../recalls/recall-list.page').then((m) => m.RecallListPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:recalls:read' },
    loadComponent: () =>
      import('../recalls/recall-detail.page').then((m) => m.RecallDetailPage),
  },
];
