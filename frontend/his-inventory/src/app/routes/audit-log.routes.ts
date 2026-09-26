import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/audit-log`; loaded by app.routes only when the user goes there. */
export const AUDIT_LOG_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'audit:log:read' },
    loadComponent: () =>
      import('../audit-log/audit-log.page').then((m) => m.AuditLogPage),
  },
];
