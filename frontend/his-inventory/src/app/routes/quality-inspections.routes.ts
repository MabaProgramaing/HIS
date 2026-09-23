import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/quality-inspections`; loaded by app.routes only when the user goes there. */
export const QUALITY_INSPECTIONS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:inspect:read' },
    loadComponent: () =>
      import('../quality/inspection-worklist.page').then(
        (m) => m.InspectionWorklistPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:inspect:read' },
    loadComponent: () =>
      import('../quality/inspection-detail.page').then(
        (m) => m.InspectionDetailPage,
      ),
  },
];
