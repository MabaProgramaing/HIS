import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/requisitions`; loaded by app.routes only when the user goes there. */
export const REQUISITIONS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:requisitions:read' },
    loadComponent: () =>
      import('../requisitions/requisition-list.page').then(
        (m) => m.RequisitionListPage,
      ),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:requisitions:read' },
    loadComponent: () =>
      import('../requisitions/requisition-form.page').then(
        (m) => m.RequisitionFormPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:requisitions:read' },
    loadComponent: () =>
      import('../requisitions/requisition-detail.page').then(
        (m) => m.RequisitionDetailPage,
      ),
  },
];
