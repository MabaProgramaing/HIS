import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';
import { BillingAlertsService } from '../alerts/alerts.service';
import { BillingNotificationsService } from '../notifications/notifications.service';

/**
 * Billing module navigation. Thirty links in one strip is a wall, so they are grouped the way an
 * accounts department is organised -- the ledger itself, then what is owed to us, then what we owe,
 * then cash, then the statements that come out of all of it -- and each group collapses.
 */
@Component({
  selector: 'his-billing-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items()" />`,
})
export class BillingNavComponent {
  private readonly alerts = inject(BillingAlertsService);
  private readonly notifications = inject(BillingNotificationsService);

  protected readonly items = computed<ModuleNavItem[]>(() => [
    { label: 'Financial Dashboard', icon: 'pi-chart-bar', routerLink: '/dashboard', group: 'Overview' },
    { label: 'Alerts', icon: 'pi-bell', routerLink: '/alerts', badge: this.alerts.total() },
    { label: 'Notifications', icon: 'pi-inbox', routerLink: '/notifications', badge: this.notifications.unread() },

    { label: 'Chart of Accounts', icon: 'pi-sitemap', routerLink: '/accounts', group: 'General Ledger' },
    { label: 'Journal Entries', icon: 'pi-book', routerLink: '/journal-entries' },
    { label: 'Recurring Journals', icon: 'pi-replay', routerLink: '/recurring-journals' },
    { label: 'Intercompany & Consolidation', icon: 'pi-sitemap', routerLink: '/intercompany' },
    { label: 'Fiscal Years', icon: 'pi-calendar', routerLink: '/fiscal-years' },
    { label: 'Numbering Sequences', icon: 'pi-hashtag', routerLink: '/numbering-sequences' },
    { label: 'Period Closing Checklist', icon: 'pi-list-check', routerLink: '/period-closing' },
    { label: 'Currencies', icon: 'pi-money-bill', routerLink: '/currencies' },
    { label: 'Exchange Rates', icon: 'pi-percentage', routerLink: '/exchange-rates' },
    { label: 'Currency Revaluation', icon: 'pi-sync', routerLink: '/currency-revaluation' },
    { label: 'Cost Centers', icon: 'pi-sitemap', routerLink: '/cost-centers' },
    { label: 'Profit Centers', icon: 'pi-chart-line', routerLink: '/profit-centers' },
    { label: 'Posting Rules', icon: 'pi-cog', routerLink: '/posting-rules' },
    { label: 'Rounding Rules', icon: 'pi-sliders-h', routerLink: '/rounding-rules' },
    { label: 'Data Scopes', icon: 'pi-shield', routerLink: '/data-scopes' },

    { label: 'Customers', icon: 'pi-users', routerLink: '/customers', group: 'Receivables' },
    { label: 'Quotations', icon: 'pi-file-edit', routerLink: '/quotations' },
    { label: 'Sales Orders', icon: 'pi-shopping-cart', routerLink: '/sales-orders' },
    { label: 'Delivery Notes', icon: 'pi-truck', routerLink: '/delivery-notes' },
    { label: 'Sales Invoices', icon: 'pi-file', routerLink: '/sales-invoices' },
    { label: 'Recurring Invoices', icon: 'pi-replay', routerLink: '/recurring-invoices' },
    { label: 'Customer Payments', icon: 'pi-wallet', routerLink: '/customer-payments' },
    { label: 'Price Lists', icon: 'pi-tags', routerLink: '/price-lists' },
    { label: 'Discounts', icon: 'pi-percentage', routerLink: '/discounts' },
    { label: 'Sales Controls', icon: 'pi-shield', routerLink: '/sales-controls' },
    { label: 'Salespeople', icon: 'pi-user', routerLink: '/salespeople' },
    { label: 'Sales Territories', icon: 'pi-map', routerLink: '/sales-territories' },
    { label: 'Sales Teams', icon: 'pi-users', routerLink: '/sales-teams' },

    { label: 'Suppliers', icon: 'pi-truck', routerLink: '/suppliers', group: 'Payables' },
    { label: 'Purchase Invoices', icon: 'pi-file-import', routerLink: '/purchase-invoices' },
    { label: 'Landed Costs', icon: 'pi-truck', routerLink: '/landed-costs' },
    { label: 'Supplier Payments', icon: 'pi-wallet', routerLink: '/supplier-payments' },

    { label: 'Bank Accounts', icon: 'pi-building-columns', routerLink: '/bank-accounts', group: 'Treasury' },
    { label: 'Bank Reconciliation', icon: 'pi-check-circle', routerLink: '/bank-reconciliations' },
    { label: 'Petty Cash', icon: 'pi-wallet', routerLink: '/petty-cash' },
    { label: 'Cheques', icon: 'pi-file', routerLink: '/cheques' },
    { label: 'Cash Forecast', icon: 'pi-chart-line', routerLink: '/cash-forecast' },

    { label: 'Fixed Assets', icon: 'pi-box', routerLink: '/fixed-assets', group: 'Assets & Budgets' },
    { label: 'Budgets', icon: 'pi-wallet', routerLink: '/budgets' },
    { label: 'Accruals', icon: 'pi-clock', routerLink: '/accruals' },
    { label: 'Prepaid Schedules', icon: 'pi-calendar', routerLink: '/prepaid-schedules' },
    { label: 'Tax', icon: 'pi-percentage', routerLink: '/tax' },

    { label: 'Integrations', icon: 'pi-key', routerLink: '/integrations', group: 'Integrations' },
    { label: 'Webhooks', icon: 'pi-send', routerLink: '/webhooks' },

    { label: 'Trial Balance', icon: 'pi-chart-bar', routerLink: '/trial-balance', group: 'Financial Statements' },
    { label: 'Balance Sheet', icon: 'pi-book', routerLink: '/balance-sheet' },
    { label: 'Income Statement', icon: 'pi-chart-line', routerLink: '/income-statement' },
    { label: 'Cash Flow Statement', icon: 'pi-wallet', routerLink: '/cash-flow-statement' },
    { label: 'Changes in Equity', icon: 'pi-chart-line', routerLink: '/statement-of-changes-in-equity' },

    { label: 'AR Aging', icon: 'pi-users', routerLink: '/ar-aging', group: 'Aging & Reconciliation' },
    { label: 'AP Aging', icon: 'pi-truck', routerLink: '/ap-aging' },
    { label: 'AR Reconciliation', icon: 'pi-check-circle', routerLink: '/ar-reconciliation' },
    { label: 'AP Reconciliation', icon: 'pi-check-circle', routerLink: '/ap-reconciliation' },
    { label: 'Tax Reconciliation', icon: 'pi-check-circle', routerLink: '/tax-reconciliation' },
    { label: 'Reconciliation Center', icon: 'pi-th-large', routerLink: '/reconciliation-center' },
  ]);

  constructor() {
    this.alerts.refreshBadge();
    this.notifications.refreshBadge();
  }
}
