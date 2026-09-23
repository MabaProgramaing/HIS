import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/rfqs`; loaded by app.routes only when the user goes there. */
export const RFQS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:rfqs:read' },
    loadComponent: () =>
      import('../rfqs/rfq-list.page').then((m) => m.RfqListPage),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:rfqs:read' },
    loadComponent: () =>
      import('../rfqs/rfq-form.page').then((m) => m.RfqFormPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:rfqs:read' },
    loadComponent: () =>
      import('../rfqs/rfq-detail.page').then((m) => m.RfqDetailPage),
  },
];
