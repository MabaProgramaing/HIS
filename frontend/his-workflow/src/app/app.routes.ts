import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:workflow' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'inbox' },
      {
        path: 'inbox',
        loadComponent: () => import('./tasks/task-inbox.page').then((m) => m.TaskInboxPage),
      },
      {
        path: 'tasks/:id',
        loadComponent: () => import('./tasks/task-detail.page').then((m) => m.TaskDetailPage),
      },
      {
        path: 'notifications',
        loadComponent: () =>
          import('./notifications/notifications.page').then((m) => m.NotificationsPage),
      },
      {
        path: 'instances',
        loadComponent: () =>
          import('./instances/instance-list.page').then((m) => m.InstanceListPage),
      },
      {
        path: 'instances/:id',
        loadComponent: () =>
          import('./instances/instance-detail.page').then((m) => m.InstanceDetailPage),
      },
      {
        path: 'definitions',
        loadComponent: () =>
          import('./definitions/definition-list.page').then((m) => m.DefinitionListPage),
      },
      {
        path: 'definitions/:id',
        loadComponent: () =>
          import('./definitions/definition-detail.page').then((m) => m.DefinitionDetailPage),
      },
      {
        path: 'templates',
        loadComponent: () =>
          import('./templates/template-list.page').then((m) => m.TemplateListPage),
      },
      {
        path: 'templates/:id',
        loadComponent: () =>
          import('./templates/template-detail.page').then((m) => m.TemplateDetailPage),
      },
      {
        path: 'delegations',
        loadComponent: () =>
          import('./delegations/delegations.page').then((m) => m.DelegationsPage),
      },
    ],
  },
];
