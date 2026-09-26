import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/issues`; loaded by app.routes only when the user goes there. */
export const ISSUES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:issues:read' },
    loadComponent: () =>
      import('../issues/issues-list.page').then((m) => m.IssuesListPage),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:issues:read' },
    loadComponent: () =>
      import('../issues/issue-stock-form.page').then(
        (m) => m.IssueStockFormPage,
      ),
  },
];
