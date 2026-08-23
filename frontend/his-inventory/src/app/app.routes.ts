import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:inventory' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'items' },
      { path: 'items', loadComponent: () => import('./items/item-list.page').then((m) => m.ItemListPage) },
      { path: 'items/new', loadComponent: () => import('./items/item-form.page').then((m) => m.ItemFormPage) },
      { path: 'items/:id', loadComponent: () => import('./items/item-form.page').then((m) => m.ItemFormPage) },
      {
        path: 'item-master-data',
        loadComponent: () => import('./item-master-data/item-master-data.page').then((m) => m.ItemMasterDataPage),
      },
      {
        path: 'warehouses',
        loadComponent: () => import('./warehouses/warehouse-list.page').then((m) => m.WarehouseListPage),
      },
      { path: 'ledger', loadComponent: () => import('./ledger/ledger.page').then((m) => m.LedgerPage) },
    ],
  },
];
