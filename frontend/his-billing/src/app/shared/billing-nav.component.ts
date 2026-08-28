import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-billing-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class BillingNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { label: 'Chart of Accounts', icon: 'pi-sitemap', routerLink: '/accounts' },
    { label: 'Currencies', icon: 'pi-money-bill', routerLink: '/currencies' },
    { label: 'Exchange Rates', icon: 'pi-percentage', routerLink: '/exchange-rates' },
    { label: 'Fiscal Years', icon: 'pi-calendar', routerLink: '/fiscal-years' },
    { label: 'Journal Entries', icon: 'pi-book', routerLink: '/journal-entries' },
    { label: 'Cost Centers', icon: 'pi-sitemap', routerLink: '/cost-centers' },
    { label: 'Profit Centers', icon: 'pi-chart-line', routerLink: '/profit-centers' },
    { label: 'Customers', icon: 'pi-users', routerLink: '/customers' },
    { label: 'Sales Invoices', icon: 'pi-file', routerLink: '/sales-invoices' },
    { label: 'Customer Payments', icon: 'pi-wallet', routerLink: '/customer-payments' },
    { label: 'Suppliers', icon: 'pi-truck', routerLink: '/suppliers' },
    { label: 'Purchase Invoices', icon: 'pi-file-import', routerLink: '/purchase-invoices' },
    { label: 'Supplier Payments', icon: 'pi-wallet', routerLink: '/supplier-payments' },
    { label: 'Bank Accounts', icon: 'pi-building-columns', routerLink: '/bank-accounts' },
    { label: 'Bank Reconciliation', icon: 'pi-check-circle', routerLink: '/bank-reconciliations' },
    { label: 'Petty Cash', icon: 'pi-wallet', routerLink: '/petty-cash' },
    { label: 'Cheques', icon: 'pi-file', routerLink: '/cheques' },
    { label: 'Price Lists', icon: 'pi-tags', routerLink: '/price-lists' },
    { label: 'Salespeople', icon: 'pi-user', routerLink: '/salespeople' },
    { label: 'Sales Territories', icon: 'pi-map', routerLink: '/sales-territories' },
    { label: 'Sales Teams', icon: 'pi-users', routerLink: '/sales-teams' },
    { label: 'Fixed Assets', icon: 'pi-box', routerLink: '/fixed-assets' },
    { label: 'Budgets', icon: 'pi-wallet', routerLink: '/budgets' },
    { label: 'Tax', icon: 'pi-percentage', routerLink: '/tax' },
    { label: 'Trial Balance', icon: 'pi-chart-bar', routerLink: '/trial-balance' },
    { label: 'Balance Sheet', icon: 'pi-book', routerLink: '/balance-sheet' },
    { label: 'Income Statement', icon: 'pi-chart-line', routerLink: '/income-statement' },
    { label: 'Cash Flow Statement', icon: 'pi-wallet', routerLink: '/cash-flow-statement' },
    { label: 'AR Aging', icon: 'pi-users', routerLink: '/ar-aging' },
    { label: 'Cash Forecast', icon: 'pi-chart-line', routerLink: '/cash-forecast' },
    { label: 'AP Aging', icon: 'pi-truck', routerLink: '/ap-aging' },
    { label: 'AR Reconciliation', icon: 'pi-check-circle', routerLink: '/ar-reconciliation' },
    { label: 'AP Reconciliation', icon: 'pi-check-circle', routerLink: '/ap-reconciliation' },
    { label: 'Tax Reconciliation', icon: 'pi-check-circle', routerLink: '/tax-reconciliation' },
    { label: 'Changes in Equity', icon: 'pi-chart-line', routerLink: '/statement-of-changes-in-equity' },
  ];
}
