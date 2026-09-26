import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/consignment`; loaded by app.routes only when the user goes there. */
export const CONSIGNMENT_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:consignment:read' },
    loadComponent: () =>
      import('../consignment/consignment-list.page').then(
        (m) => m.ConsignmentListPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:consignment:read' },
    loadComponent: () =>
      import('../consignment/consignment-detail.page').then(
        (m) => m.ConsignmentDetailPage,
      ),
  },
];
