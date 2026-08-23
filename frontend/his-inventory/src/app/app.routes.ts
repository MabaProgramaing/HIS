import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:inventory' },
    loadComponent: () => import('./pages/home/home.page').then((m) => m.HomePage),
  },
];
