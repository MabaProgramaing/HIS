import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/disposals`; loaded by app.routes only when the user goes there. */
export const DISPOSALS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:disposals:read' },
    loadComponent: () =>
      import('../disposals/disposal-list.page').then((m) => m.DisposalListPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:disposals:read' },
    loadComponent: () =>
      import('../disposals/disposal-detail.page').then(
        (m) => m.DisposalDetailPage,
      ),
  },
];
