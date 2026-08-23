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

      {
        path: 'job-master-data',
        loadComponent: () => import('./job-master-data/job-master-data.page').then((m) => m.JobMasterDataPage),
      },

      { path: 'jobs', loadComponent: () => import('./jobs/job-list.page').then((m) => m.JobListPage) },
      { path: 'jobs/new', loadComponent: () => import('./jobs/job-form.page').then((m) => m.JobFormPage) },
      { path: 'jobs/:id', loadComponent: () => import('./jobs/job-form.page').then((m) => m.JobFormPage) },

      {
        path: 'workforce-establishments',
        loadComponent: () =>
          import('./workforce-establishments/workforce-establishment-list.page').then((m) => m.WorkforceEstablishmentListPage),
      },
      {
        path: 'workforce-establishments/new',
        loadComponent: () =>
          import('./workforce-establishments/workforce-establishment-form.page').then((m) => m.WorkforceEstablishmentFormPage),
      },
      {
        path: 'workforce-establishments/:id',
        loadComponent: () =>
          import('./workforce-establishments/workforce-establishment-form.page').then((m) => m.WorkforceEstablishmentFormPage),
      },

      { path: 'positions', loadComponent: () => import('./positions/position-list.page').then((m) => m.PositionListPage) },
      { path: 'positions/new', loadComponent: () => import('./positions/position-form.page').then((m) => m.PositionFormPage) },
      { path: 'positions/:id', loadComponent: () => import('./positions/position-form.page').then((m) => m.PositionFormPage) },

      { path: 'employees', loadComponent: () => import('./employees/employee-list.page').then((m) => m.EmployeeListPage) },
      { path: 'employees/new', loadComponent: () => import('./employees/employee-hire.page').then((m) => m.EmployeeHirePage) },
      { path: 'employees/:id', loadComponent: () => import('./employees/employee-detail.page').then((m) => m.EmployeeDetailPage) },
    ],
  },
];
