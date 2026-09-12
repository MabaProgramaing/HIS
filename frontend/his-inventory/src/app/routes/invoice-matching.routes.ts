import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/invoice-matching`; loaded by app.routes only when the user goes there. */
export const INVOICE_MATCHING_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:invoice-matching:read' },
    loadComponent: () =>
      import('../invoice-matching/invoice-matching.page').then(
        (m) => m.InvoiceMatchingPage,
      ),
  },
];
