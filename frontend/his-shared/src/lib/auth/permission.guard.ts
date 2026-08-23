import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Route-level permission check, not just "is logged in". Configure per route with:
 *   { path: 'patients', canActivate: [authGuard, permissionGuard], data: { permission: 'module:emr' } }
 */
export const permissionGuard: CanActivateFn = (route) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  const requiredPermission = route.data['permission'] as string | undefined;

  if (!requiredPermission) {
    return true;
  }

  const check = (user: { moduleAccess: readonly string[] } | null): boolean => {
    const hasPermission = user?.moduleAccess.includes(requiredPermission.replace('module:', '')) ?? false;

    if (!hasPermission) {
      void router.navigateByUrl('/access-denied');
    }

    return hasPermission;
  };

  if (authService.isAuthenticated()) {
    return check(authService.currentUser());
  }

  return authService.bootstrap().pipe(map(check));
};
