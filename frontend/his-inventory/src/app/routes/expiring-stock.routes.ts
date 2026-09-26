import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/expiring-stock`; loaded by app.routes only when the user goes there. */
export const EXPIRING_STOCK_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:reports:read' },
    loadComponent: () =>
      import('../expiring-stock/expiring-stock.page').then(
        (m) => m.ExpiringStockPage,
      ),
  },
];
