import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/picking-policies`; loaded by app.routes only when the user goes there. */
export const PICKING_POLICIES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:picking-policies:read' },
    loadComponent: () =>
      import('../distribution/picking-policy.page').then(
        (m) => m.PickingPolicyPage,
      ),
  },
];
