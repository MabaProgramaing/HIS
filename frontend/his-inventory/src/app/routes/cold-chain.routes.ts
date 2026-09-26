import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/cold-chain`; loaded by app.routes only when the user goes there. */
export const COLD_CHAIN_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:coldchain:read' },
    loadComponent: () =>
      import('../cold-chain/cold-chain.page').then((m) => m.ColdChainPage),
  },
];
