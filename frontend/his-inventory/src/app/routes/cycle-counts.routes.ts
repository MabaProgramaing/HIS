import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';
import { scannerModeRedirectGuard } from '../scanner/scanner-mode.guard';

/** Lazy route table for `/cycle-counts`; loaded by app.routes only when the user goes there. */
export const CYCLE_COUNTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cycle-counts:read' },
    loadComponent: () =>
      import('../cycle-counts/cycle-count-list.page').then(
        (m) => m.CycleCountListPage,
      ),
  },
  {
    path: 'new',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cycle-counts:read' },
    loadComponent: () =>
      import('../cycle-counts/cycle-count-form.page').then(
        (m) => m.CycleCountFormPage,
      ),
  },
  {
    // The handheld layout of the same document; the desktop route below redirects here in scanner mode.
    path: ':id/scan',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:cycle-counts:write' },
    loadComponent: () => import('../scanner/count-scan.page').then((m) => m.CountScanPage),
  },
  {
    path: ':id',
    canActivate: [permissionGuard, scannerModeRedirectGuard],
    data: { permission: 'inventory:cycle-counts:read' },
    loadComponent: () =>
      import('../cycle-counts/cycle-count-detail.page').then(
        (m) => m.CycleCountDetailPage,
      ),
  },
];
