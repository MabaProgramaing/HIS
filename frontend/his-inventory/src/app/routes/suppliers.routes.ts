import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/suppliers`; loaded by app.routes only when the user goes there. */
export const SUPPLIERS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:suppliers:read' },
    loadComponent: () =>
      import('../suppliers/supplier-list.page').then((m) => m.SupplierListPage),
  },
  {
    path: ':id/scorecard',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:suppliers:read' },
    loadComponent: () =>
      import('../suppliers/supplier-scorecard.page').then(
        (m) => m.SupplierScorecardPage,
      ),
  },
  {
    path: ':id/catalog',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:suppliers:read' },
    loadComponent: () =>
      import('../suppliers/supplier-catalog.page').then(
        (m) => m.SupplierCatalogPage,
      ),
  },
];
