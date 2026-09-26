import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateFn, Router } from '@angular/router';
import { ScannerModeService } from './scanner-mode.service';

/**
 * Sends a session that has switched to scanner mode from a document's desktop page to its scanner
 * page (`.../:id` -> `.../:id/scan`). Put on the desktop route only; the scanner route is always
 * reachable directly, and the back arrow on it leads to the desktop page without flipping the mode.
 * The redirect skips when the desktop page was asked for explicitly with `?desktop=1`.
 */
export const scannerModeRedirectGuard: CanActivateFn = (route: ActivatedRouteSnapshot) => {
  const scannerMode = inject(ScannerModeService);
  const router = inject(Router);

  if (!scannerMode.enabled() || route.queryParamMap.has('desktop')) {
    return true;
  }

  const segments = route.pathFromRoot.flatMap((r) => r.url.map((u) => u.path));
  return router.createUrlTree(['/', ...segments, 'scan']);
};
