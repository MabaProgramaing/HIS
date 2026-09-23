import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/integration`; loaded by app.routes only when the user goes there. */
export const INTEGRATION_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:integration:read' },
    loadComponent: () =>
      import('../integration/integration-diagnostics.page').then(
        (m) => m.IntegrationDiagnosticsPage,
      ),
  },
];
