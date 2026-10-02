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
    // One item, one route. This used to load the 698-line form while `:id/360` loaded the read
    // view, so looking at an item and correcting it were different pages. Both now open the
    // workspace; they differ only in which tab a bare URL lands on, so every link that existed
    // before still arrives somewhere sensible.
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read', defaultTab: 'profile' },
    loadComponent: () => import('../items/item-360.page').then((m) => m.Item360Page),
  },
  {
    path: ':id/360',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:items:read', defaultTab: 'overview' },
    loadComponent: () => import('../items/item-360.page').then((m) => m.Item360Page),
  },
  {
    path: ':itemId/movement-analysis',
    canActivate: [permissionGuard],
    // The only thing on this page is the analysis, and the query behind it needs
    // inventory:reports:read -- guarding on items:read alone let someone reach a guaranteed 403.
    data: { permission: 'inventory:reports:read' },
    loadComponent: () =>
      import('../item-movement-analysis/item-movement-analysis.page').then(
        (m) => m.ItemMovementAnalysisPage,
      ),
  },
];
