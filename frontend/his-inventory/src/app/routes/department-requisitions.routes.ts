import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/department-requisitions`; loaded by app.routes only when the user goes there. */
export const DEPARTMENT_REQUISITIONS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:department-requisitions:read' },
    loadComponent: () =>
      import('../distribution/requisition-list.page').then(
        (m) => m.RequisitionListPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:department-requisitions:read' },
    loadComponent: () =>
      import('../distribution/requisition-detail.page').then(
        (m) => m.RequisitionDetailPage,
      ),
  },
];
