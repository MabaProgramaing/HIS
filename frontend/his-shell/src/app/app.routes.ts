import { Route } from '@angular/router';
import { authGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login/login.page').then((m) => m.LoginPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/launcher/launcher.page').then((m) => m.LauncherPage),
  },
];
