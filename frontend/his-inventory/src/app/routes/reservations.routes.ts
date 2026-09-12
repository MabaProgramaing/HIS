import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/reservations`; loaded by app.routes only when the user goes there. */
export const RESERVATIONS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:reservations:read' },
    loadComponent: () =>
      import('../reservations/reservation-list.page').then(
        (m) => m.ReservationListPage,
      ),
  },
];
