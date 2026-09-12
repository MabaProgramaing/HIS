import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/warehouses`; loaded by app.routes only when the user goes there. */
export const WAREHOUSES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:warehouses:read' },
    loadComponent: () =>
      import('../warehouses/warehouse-list.page').then(
        (m) => m.WarehouseListPage,
      ),
  },
];
