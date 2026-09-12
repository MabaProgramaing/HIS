import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/barcodes`; loaded by app.routes only when the user goes there. */
export const BARCODES_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:barcodes:read' },
    loadComponent: () =>
      import('../barcodes/barcode.page').then((m) => m.BarcodePage),
  },
];
