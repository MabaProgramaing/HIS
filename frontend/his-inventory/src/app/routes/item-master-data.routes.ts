import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/item-master-data`; loaded by app.routes only when the user goes there. */
export const ITEM_MASTER_DATA_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:item-categories:read' },
    loadComponent: () =>
      import('../item-master-data/item-master-data.page').then(
        (m) => m.ItemMasterDataPage,
      ),
  },
];
