import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/supplier-scorecards`; loaded by app.routes only when the user goes there. */
export const SUPPLIER_SCORECARDS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:suppliers:scorecard' },
    loadComponent: () =>
      import('../supplier-scorecards/scorecard.page').then(
        (m) => m.ScorecardPage,
      ),
  },
];
