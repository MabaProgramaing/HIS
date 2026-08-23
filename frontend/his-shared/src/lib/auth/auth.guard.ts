import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Requires an authenticated session. If bootstrap() hasn't resolved yet (e.g. a module opened
 * directly in a new tab), waits for it instead of redirecting prematurely.
 */
export const authGuard: CanActivateFn = () => {
  const authService = inject(AuthService);

  if (authService.isAuthenticated()) {
    return true;
  }

  if (authService.bootstrapped()) {
    authService.redirectToLogin();
    return false;
  }

  return authService.bootstrap().pipe(
    map((user) => {
      if (user) {
        return true;
      }

      authService.redirectToLogin();
      return false;
    }),
  );
};
