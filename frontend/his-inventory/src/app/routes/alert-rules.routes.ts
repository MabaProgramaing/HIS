import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/alert-rules`; loaded by app.routes only when the user goes there. */
export const ALERT_RULES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:alert-rules:read' },
    loadComponent: () =>
      import('../alert-rules/alert-rule-list.page').then(
        (m) => m.AlertRuleListPage,
      ),
  },
];
