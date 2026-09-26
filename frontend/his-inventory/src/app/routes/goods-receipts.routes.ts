import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/goods-receipts`; loaded by app.routes only when the user goes there. */
export const GOODS_RECEIPTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:goods-receipts:read' },
    loadComponent: () =>
      import('../goods-receipts/goods-receipt-list.page').then(
        (m) => m.GoodsReceiptListPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:goods-receipts:read' },
    loadComponent: () =>
      import('../goods-receipts/goods-receipt-detail.page').then(
        (m) => m.GoodsReceiptDetailPage,
      ),
  },
];
