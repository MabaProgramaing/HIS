import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from './auth.service';
import type { CurrentUser } from '../models/current-user.model';

/**
 * Route-level permission check, not just "is logged in". Configure per route with:
 *   { path: 'patients', canActivate: [authGuard, permissionGuard], data: { permission: 'module:emr' } }
 * Works for any permission code -- module:* and admin:* alike -- since it checks the raw permission
 * set decoded from the access token, the same codes the backend itself enforces.
 */
export const permissionGuard: CanActivateFn = (route) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  const requiredPermission = route.data['permission'] as string | undefined;

  if (!requiredPermission) {
    return true;
  }

  const check = (user: CurrentUser | null): boolean => {
    const hasPermission = user?.permissions.includes(requiredPermission) ?? false;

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
