import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/rfid`; loaded by app.routes only when the user goes there. */
export const RFID_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:rfid:read' },
    loadComponent: () => import('../rfid/rfid.page').then((m) => m.RfidPage),
  },
];
