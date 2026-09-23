import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/adjustments`; loaded by app.routes only when the user goes there. */
export const ADJUSTMENTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:adjustments:read' },
    loadComponent: () =>
      import('../adjustments/adjustment-list.page').then(
        (m) => m.AdjustmentListPage,
      ),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:adjustments:read' },
    loadComponent: () =>
      import('../adjustments/adjustment-form.page').then(
        (m) => m.AdjustmentFormPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:adjustments:read' },
    loadComponent: () =>
      import('../adjustments/adjustment-detail.page').then(
        (m) => m.AdjustmentDetailPage,
      ),
  },
];
