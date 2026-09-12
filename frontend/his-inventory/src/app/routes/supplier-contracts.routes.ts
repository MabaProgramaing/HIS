import { Route } from '@angular/router';
import { permissionGuard } from '@greenland/his-shared';

/** Lazy route table for `/supplier-contracts`; loaded by app.routes only when the user goes there. */
export const SUPPLIER_CONTRACTS_ROUTES: Route[] = [
  {
    path: '',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:contracts:read' },
    loadComponent: () =>
      import('../supplier-contracts/supplier-contract-list.page').then(
        (m) => m.SupplierContractListPage,
      ),
  },
  {
    path: ':id',
    canActivate: [permissionGuard],
    data: { permission: 'inventory:contracts:read' },
    loadComponent: () =>
      import('../supplier-contracts/supplier-contract-detail.page').then(
        (m) => m.SupplierContractDetailPage,
      ),
  },
];
