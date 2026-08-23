import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:hr' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'organizations' },

      {
        path: 'organizations',
        loadComponent: () => import('./organizations/organization-list.page').then((m) => m.OrganizationListPage),
      },
      {
        path: 'organizations/new',
        loadComponent: () => import('./organizations/organization-form.page').then((m) => m.OrganizationFormPage),
      },
      {
        path: 'organizations/:id',
        loadComponent: () => import('./organizations/organization-form.page').then((m) => m.OrganizationFormPage),
      },

      { path: 'facilities', loadComponent: () => import('./facilities/facility-list.page').then((m) => m.FacilityListPage) },
      { path: 'facilities/new', loadComponent: () => import('./facilities/facility-form.page').then((m) => m.FacilityFormPage) },
      { path: 'facilities/:id', loadComponent: () => import('./facilities/facility-form.page').then((m) => m.FacilityFormPage) },

      { path: 'org-units', loadComponent: () => import('./org-units/org-unit-list.page').then((m) => m.OrgUnitListPage) },
      { path: 'org-units/new', loadComponent: () => import('./org-units/org-unit-form.page').then((m) => m.OrgUnitFormPage) },
      { path: 'org-units/:id', loadComponent: () => import('./org-units/org-unit-form.page').then((m) => m.OrgUnitFormPage) },

      {
        path: 'cost-centers',
        loadComponent: () => import('./cost-centers/cost-center-list.page').then((m) => m.CostCenterListPage),
      },
      {
        path: 'cost-centers/new',
        loadComponent: () => import('./cost-centers/cost-center-form.page').then((m) => m.CostCenterFormPage),
      },
      {
        path: 'cost-centers/:id',
        loadComponent: () => import('./cost-centers/cost-center-form.page').then((m) => m.CostCenterFormPage),
      },
    ],
  },
];
