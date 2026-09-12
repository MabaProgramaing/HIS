import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/trace`; loaded by app.routes only when the user goes there. */
export const TRACE_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:stock-lots:read' },
    loadComponent: () =>
      import('../traceability/trace-explorer.page').then(
        (m) => m.TraceExplorerPage,
      ),
  },
];
