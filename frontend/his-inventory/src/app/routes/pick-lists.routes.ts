import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';
import { scannerModeRedirectGuard } from '../scanner/scanner-mode.guard';

/** Lazy route table for `/pick-lists`; loaded by app.routes only when the user goes there. */
export const PICK_LISTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:picking:read' },
    loadComponent: () =>
      import('../distribution/pick-list.page').then((m) => m.PickListPage),
  },
  {
    // The handheld layout of the same document; the desktop route below redirects here in scanner mode.
    path: ':id/scan',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:picking:write' },
    loadComponent: () => import('../scanner/pick-scan.page').then((m) => m.PickScanPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard, scannerModeRedirectGuard],
    data: { permission: 'inventory:picking:read' },
    loadComponent: () =>
      import('../distribution/pick-list.page').then((m) => m.PickListPage),
  },
];
