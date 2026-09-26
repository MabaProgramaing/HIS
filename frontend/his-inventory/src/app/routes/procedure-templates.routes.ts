import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/procedure-templates`; loaded by app.routes only when the user goes there. */
export const PROCEDURE_TEMPLATES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:procedure-templates:read' },
    loadComponent: () =>
      import('../procedures/procedure-template.page').then(
        (m) => m.ProcedureTemplatePage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:procedure-templates:read' },
    loadComponent: () =>
      import('../procedures/procedure-template-detail.page').then(
        (m) => m.ProcedureTemplateDetailPage,
      ),
  },
];
