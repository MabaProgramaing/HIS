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
      { path: 'cost-centers', loadComponent: () => import('./cost-centers/cost-center-list.page').then((m) => m.CostCenterListPage) },
      { path: 'profit-centers', loadComponent: () => import('./profit-centers/profit-center-list.page').then((m) => m.ProfitCenterListPage) },
      { path: 'customers', loadComponent: () => import('./customers/customer-list.page').then((m) => m.CustomerListPage) },
      { path: 'sales-invoices', loadComponent: () => import('./sales-invoices/sales-invoice-list.page').then((m) => m.SalesInvoiceListPage) },
      { path: 'suppliers', loadComponent: () => import('./suppliers/supplier-list.page').then((m) => m.SupplierListPage) },
      { path: 'purchase-invoices', loadComponent: () => import('./purchase-invoices/purchase-invoice-list.page').then((m) => m.PurchaseInvoiceListPage) },
      { path: 'customer-payments', loadComponent: () => import('./customer-payments/customer-payment-list.page').then((m) => m.CustomerPaymentListPage) },
      { path: 'supplier-payments', loadComponent: () => import('./supplier-payments/supplier-payment-list.page').then((m) => m.SupplierPaymentListPage) },
      { path: 'bank-accounts', loadComponent: () => import('./bank-accounts/bank-account-list.page').then((m) => m.BankAccountListPage) },
      { path: 'bank-reconciliations', loadComponent: () => import('./bank-reconciliations/bank-reconciliation.page').then((m) => m.BankReconciliationPage) },
      { path: 'petty-cash', loadComponent: () => import('./petty-cash/petty-cash.page').then((m) => m.PettyCashPage) },
      { path: 'cheques', loadComponent: () => import('./cheques/cheque.page').then((m) => m.ChequePage) },
      { path: 'trial-balance', loadComponent: () => import('./reports/trial-balance.page').then((m) => m.TrialBalancePage) },
      { path: 'balance-sheet', loadComponent: () => import('./reports/balance-sheet.page').then((m) => m.BalanceSheetPage) },
      { path: 'income-statement', loadComponent: () => import('./reports/income-statement.page').then((m) => m.IncomeStatementPage) },
      { path: 'cash-flow-statement', loadComponent: () => import('./reports/cash-flow-statement.page').then((m) => m.CashFlowStatementPage) },
      { path: 'ar-aging', loadComponent: () => import('./reports/ar-aging.page').then((m) => m.ArAgingPage) },
      { path: 'ap-aging', loadComponent: () => import('./reports/ap-aging.page').then((m) => m.ApAgingPage) },
      { path: 'ar-reconciliation', loadComponent: () => import('./reports/ar-reconciliation.page').then((m) => m.ArReconciliationPage) },
      { path: 'ap-reconciliation', loadComponent: () => import('./reports/ap-reconciliation.page').then((m) => m.ApReconciliationPage) },
      { path: 'statement-of-changes-in-equity', loadComponent: () => import('./reports/statement-of-changes-in-equity.page').then((m) => m.StatementOfChangesInEquityPage) },
    ],
  },
];
