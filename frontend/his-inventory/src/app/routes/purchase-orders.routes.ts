import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/purchase-orders`; loaded by app.routes only when the user goes there. */
export const PURCHASE_ORDERS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:purchase-orders:read' },
    loadComponent: () =>
      import('../purchase-orders/purchase-order-list.page').then(
        (m) => m.PurchaseOrderListPage,
      ),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:purchase-orders:read' },
    loadComponent: () =>
      import('../purchase-orders/purchase-order-form.page').then(
        (m) => m.PurchaseOrderFormPage,
      ),
  },
  {
    path: ':id/edit',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:purchase-orders:read' },
    loadComponent: () =>
      import('../purchase-orders/purchase-order-form.page').then(
        (m) => m.PurchaseOrderFormPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:purchase-orders:read' },
    loadComponent: () =>
      import('../purchase-orders/purchase-order-detail.page').then(
        (m) => m.PurchaseOrderDetailPage,
      ),
  },
];
