import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/asns`; loaded by app.routes only when the user goes there. */
export const ASNS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:asn:read' },
    loadComponent: () =>
      import('../asns/asn-list.page').then((m) => m.AsnListPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:asn:read' },
    loadComponent: () =>
      import('../asns/asn-detail.page').then((m) => m.AsnDetailPage),
  },
];
