import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/ledger`; loaded by app.routes only when the user goes there. */
export const LEDGER_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:ledger:read' },
    loadComponent: () =>
      import('../ledger/ledger.page').then((m) => m.LedgerPage),
  },
];
