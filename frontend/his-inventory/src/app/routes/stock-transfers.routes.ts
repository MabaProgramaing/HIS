import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/stock-transfers`; loaded by app.routes only when the user goes there. */
export const STOCK_TRANSFERS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:transfers:read' },
    loadComponent: () =>
      import('../distribution/transfer-list.page').then(
        (m) => m.TransferListPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:transfers:read' },
    loadComponent: () =>
      import('../distribution/transfer-detail.page').then(
        (m) => m.TransferDetailPage,
      ),
  },
];
