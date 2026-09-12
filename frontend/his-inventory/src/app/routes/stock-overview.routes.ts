import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/stock-overview`; loaded by app.routes only when the user goes there. */
export const STOCK_OVERVIEW_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:reports:read' },
    loadComponent: () =>
      import('../stock-overview/stock-overview.page').then(
        (m) => m.StockOverviewPage,
      ),
  },
];
