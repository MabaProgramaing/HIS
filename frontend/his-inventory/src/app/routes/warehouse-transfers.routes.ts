import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/warehouse-transfers`; loaded by app.routes only when the user goes there. */
export const WAREHOUSE_TRANSFERS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:transfers:read' },
    loadComponent: () =>
      import('../warehouse-transfers/warehouse-transfer-list.page').then(
        (m) => m.WarehouseTransferListPage,
      ),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:transfers:read' },
    loadComponent: () =>
      import('../warehouse-transfers/warehouse-transfer-form.page').then(
        (m) => m.WarehouseTransferFormPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:transfers:read' },
    loadComponent: () =>
      import('../warehouse-transfers/warehouse-transfer-detail.page').then(
        (m) => m.WarehouseTransferDetailPage,
      ),
  },
];
