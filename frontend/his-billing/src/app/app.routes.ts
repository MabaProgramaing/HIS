import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:billing' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'accounts' },
      { path: 'accounts', loadComponent: () => import('./accounts/account-list.page').then((m) => m.AccountListPage) },
      { path: 'currencies', loadComponent: () => import('./currencies/currency-list.page').then((m) => m.CurrencyListPage) },
      { path: 'exchange-rates', loadComponent: () => import('./exchange-rates/exchange-rate-list.page').then((m) => m.ExchangeRateListPage) },
      { path: 'fiscal-years', loadComponent: () => import('./fiscal-years/fiscal-year-list.page').then((m) => m.FiscalYearListPage) },
      { path: 'journal-entries', loadComponent: () => import('./journal-entries/journal-entry-list.page').then((m) => m.JournalEntryListPage) },
    ],
  },
];
