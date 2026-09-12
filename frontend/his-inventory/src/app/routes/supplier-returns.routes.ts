import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/supplier-returns`; loaded by app.routes only when the user goes there. */
export const SUPPLIER_RETURNS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:supplier-returns:read' },
    loadComponent: () =>
      import('../quality/supplier-return-list.page').then(
        (m) => m.SupplierReturnListPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:supplier-returns:read' },
    loadComponent: () =>
      import('../quality/supplier-return-detail.page').then(
        (m) => m.SupplierReturnDetailPage,
      ),
  },
];
