import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/classification`; loaded by app.routes only when the user goes there. */
export const CLASSIFICATION_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:classification:read' },
    loadComponent: () =>
      import('../classification/classification.page').then(
        (m) => m.ClassificationPage,
      ),
  },
];
