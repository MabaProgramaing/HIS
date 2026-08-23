import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'forgot-password',
    loadComponent: () => import('./pages/forgot-password/forgot-password.page').then((m) => m.ForgotPasswordPage),
  },
  {
    path: 'reset-password',
    loadComponent: () => import('./pages/reset-password/reset-password.page').then((m) => m.ResetPasswordPage),
  },
  {
    path: 'access-denied',
    loadComponent: () => import('./pages/access-denied/access-denied.page').then((m) => m.AccessDeniedPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/shell-layout/shell-layout.page').then((m) => m.ShellLayoutPage),
    children: [
      {
        path: '',
        loadComponent: () => import('./pages/launcher/launcher.page').then((m) => m.LauncherPage),
      },
      {
        path: 'security',
        loadComponent: () => import('./pages/security/security.page').then((m) => m.SecurityPage),
      },
      {
        path: 'admin',
        loadComponent: () => import('./pages/admin/admin-home/admin-home.page').then((m) => m.AdminHomePage),
      },
      {
        path: 'admin/users',
        canActivate: [permissionGuard],
        data: { permission: 'admin:users:read' },
        loadComponent: () => import('./pages/admin/users-list/users-list.page').then((m) => m.UsersListPage),
      },
      {
        path: 'admin/users/:id',
        canActivate: [permissionGuard],
        data: { permission: 'admin:users:read' },
        loadComponent: () => import('./pages/admin/user-detail/user-detail.page').then((m) => m.UserDetailPage),
      },
      {
        path: 'admin/roles',
        canActivate: [permissionGuard],
        data: { permission: 'admin:roles:read' },
        loadComponent: () => import('./pages/admin/roles-list/roles-list.page').then((m) => m.RolesListPage),
      },
      {
        path: 'admin/roles/:id',
        canActivate: [permissionGuard],
        data: { permission: 'admin:roles:read' },
        loadComponent: () => import('./pages/admin/role-detail/role-detail.page').then((m) => m.RoleDetailPage),
      },
      {
        path: 'admin/audit',
        canActivate: [permissionGuard],
        data: { permission: 'admin:audit:read' },
        loadComponent: () => import('./pages/admin/audit-list/audit-list.page').then((m) => m.AuditListPage),
      },
    ],
  },
];
