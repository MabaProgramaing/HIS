import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/manufacturers`; loaded by app.routes only when the user goes there. */
export const MANUFACTURERS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:manufacturers:read' },
    loadComponent: () =>
      import('../manufacturers/manufacturer-list.page').then(
        (m) => m.ManufacturerListPage,
      ),
  },
];
