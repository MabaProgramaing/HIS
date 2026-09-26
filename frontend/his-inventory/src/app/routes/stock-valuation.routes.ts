import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/stock-valuation`; loaded by app.routes only when the user goes there. */
export const STOCK_VALUATION_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cost:view' },
    loadComponent: () =>
      import('../stock-valuation/stock-valuation.page').then(
        (m) => m.StockValuationPage,
      ),
  },
];
