import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/pick-lists`; loaded by app.routes only when the user goes there. */
export const PICK_LISTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:picking:read' },
    loadComponent: () =>
      import('../distribution/pick-list.page').then((m) => m.PickListPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:picking:read' },
    loadComponent: () =>
      import('../distribution/pick-list.page').then((m) => m.PickListPage),
  },
];
