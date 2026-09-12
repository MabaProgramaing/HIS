import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/cycle-counts`; loaded by app.routes only when the user goes there. */
export const CYCLE_COUNTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cycle-counts:read' },
    loadComponent: () =>
      import('../cycle-counts/cycle-count-list.page').then(
        (m) => m.CycleCountListPage,
      ),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cycle-counts:read' },
    loadComponent: () =>
      import('../cycle-counts/cycle-count-form.page').then(
        (m) => m.CycleCountFormPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cycle-counts:read' },
    loadComponent: () =>
      import('../cycle-counts/cycle-count-detail.page').then(
        (m) => m.CycleCountDetailPage,
      ),
  },
];
