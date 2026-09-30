import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/items`; loaded by app.routes only when the user goes there. */
export const ITEMS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read' },
    loadComponent: () =>
      import('../items/item-list.page').then((m) => m.ItemListPage),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read' },
    loadComponent: () =>
      import('../items/item-form.page').then((m) => m.ItemFormPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read' },
    loadComponent: () =>
      import('../items/item-form.page').then((m) => m.ItemFormPage),
  },
  {
    path: ':id/360',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read' },
    loadComponent: () => import('../items/item-360.page').then((m) => m.Item360Page),
  },
  {
    path: ':itemId/movement-analysis',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read' },
    loadComponent: () =>
      import('../item-movement-analysis/item-movement-analysis.page').then(
        (m) => m.ItemMovementAnalysisPage,
      ),
  },
];
