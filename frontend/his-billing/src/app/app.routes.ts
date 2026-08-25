import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:billing' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'accounts' },
      { path: 'accounts', loadComponent: () => import('./accounts/account-list.page').then((m) => m.AccountListPage) },
    ],
  },
];
