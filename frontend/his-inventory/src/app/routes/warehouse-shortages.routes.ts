import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/warehouse-shortages`; loaded by app.routes only when the user goes there. */
export const WAREHOUSE_SHORTAGES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:reports:read' },
    loadComponent: () =>
      import('../warehouse-shortages/warehouse-shortages.page').then(
        (m) => m.WarehouseShortagesPage,
      ),
  },
];
