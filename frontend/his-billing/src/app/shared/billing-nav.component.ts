import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';
import { BillingAlertsService } from '../alerts/alerts.service';
import { BillingNotificationsService } from '../notifications/notifications.service';

/**
 * Billing module navigation. Sixty screens as sixty links is a wall, so each family of screens
 * (selling, buying, the ledger, cash, the statements ...) is one link, and its screens open as a tab
 * bar across the top of the page.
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

  // Ordered by how often an accounts team opens them in a working day: the dashboard and its inbox,
  // then selling and buying, then the ledger and cash, then the statements, and last the setup
  // screens that are touched once and left alone.
  protected readonly items = computed<ModuleNavItem[]>(() => [
    {
      label: 'Overview',
      icon: 'pi-chart-bar',
      routerLink: '/dashboard',
      badge: this.alerts.total() + this.notifications.unread(),
      tabs: [
        { label: 'Financial Dashboard', icon: 'pi-chart-bar', routerLink: '/dashboard' },
        { label: 'Alerts', icon: 'pi-bell', routerLink: '/alerts' },
        { label: 'Notifications', icon: 'pi-inbox', routerLink: '/notifications' },
      ],
    },
    {
      label: 'Sales',
      icon: 'pi-file',
      routerLink: '/sales-invoices',
      tabs: [
        { label: 'Sales Invoices', icon: 'pi-file', routerLink: '/sales-invoices' },
        { label: 'Customers', icon: 'pi-users', routerLink: '/customers' },
        { label: 'Customer Payments', icon: 'pi-wallet', routerLink: '/customer-payments' },
        { label: 'Quotations', icon: 'pi-file-edit', routerLink: '/quotations' },
        { label: 'Sales Orders', icon: 'pi-shopping-cart', routerLink: '/sales-orders' },
        { label: 'Delivery Notes', icon: 'pi-truck', routerLink: '/delivery-notes' },
        { label: 'Recurring Invoices', icon: 'pi-replay', routerLink: '/recurring-invoices' },
        { label: 'Patient Charges', icon: 'pi-heart', routerLink: '/patient-charges' },
      ],
    },
    {
      label: 'Purchasing',
      icon: 'pi-file-import',
      routerLink: '/purchase-invoices',
      tabs: [
        { label: 'Purchase Invoices', icon: 'pi-file-import', routerLink: '/purchase-invoices' },
        { label: 'Suppliers', icon: 'pi-truck', routerLink: '/suppliers' },
        { label: 'Supplier Payments', icon: 'pi-wallet', routerLink: '/supplier-payments' },
        { label: 'Landed Costs', icon: 'pi-truck', routerLink: '/landed-costs' },
      ],
    },
    {
      label: 'General Ledger',
      icon: 'pi-book',
      routerLink: '/journal-entries',
      tabs: [
        { label: 'Journal Entries', icon: 'pi-book', routerLink: '/journal-entries' },
        { label: 'Chart of Accounts', icon: 'pi-sitemap', routerLink: '/accounts' },
        { label: 'Recurring Journals', icon: 'pi-replay', routerLink: '/recurring-journals' },
        { label: 'Intercompany & Consolidation', icon: 'pi-sitemap', routerLink: '/intercompany' },
      ],
    },
    {
      label: 'Treasury',
      icon: 'pi-building-columns',
      routerLink: '/bank-accounts',
      tabs: [
        { label: 'Bank Accounts', icon: 'pi-building-columns', routerLink: '/bank-accounts' },
        { label: 'Bank Reconciliation', icon: 'pi-check-circle', routerLink: '/bank-reconciliations' },
        { label: 'Petty Cash', icon: 'pi-wallet', routerLink: '/petty-cash' },
        { label: 'Cheques', icon: 'pi-file', routerLink: '/cheques' },
        { label: 'Cash Forecast', icon: 'pi-chart-line', routerLink: '/cash-forecast' },
      ],
    },
    {
      label: 'Financial Statements',
      icon: 'pi-chart-line',
      routerLink: '/trial-balance',
      tabs: [
        { label: 'Trial Balance', icon: 'pi-chart-bar', routerLink: '/trial-balance' },
        { label: 'Balance Sheet', icon: 'pi-book', routerLink: '/balance-sheet' },
        { label: 'Income Statement', icon: 'pi-chart-line', routerLink: '/income-statement' },
        { label: 'Cash Flow Statement', icon: 'pi-wallet', routerLink: '/cash-flow-statement' },
        { label: 'Changes in Equity', icon: 'pi-chart-line', routerLink: '/statement-of-changes-in-equity' },
        { label: 'Profitability', icon: 'pi-percentage', routerLink: '/profitability' },
      ],
    },
    {
      label: 'Aging & Reconciliation',
      icon: 'pi-check-circle',
      routerLink: '/ar-aging',
      tabs: [
        { label: 'AR Aging', icon: 'pi-users', routerLink: '/ar-aging' },
        { label: 'AP Aging', icon: 'pi-truck', routerLink: '/ap-aging' },
        { label: 'AR Reconciliation', icon: 'pi-check-circle', routerLink: '/ar-reconciliation' },
        { label: 'AP Reconciliation', icon: 'pi-check-circle', routerLink: '/ap-reconciliation' },
        { label: 'Tax Reconciliation', icon: 'pi-check-circle', routerLink: '/tax-reconciliation' },
        { label: 'Reconciliation Center', icon: 'pi-th-large', routerLink: '/reconciliation-center' },
      ],
    },
    {
      label: 'Assets & Budgets',
      icon: 'pi-box',
      routerLink: '/fixed-assets',
      tabs: [
        { label: 'Fixed Assets', icon: 'pi-box', routerLink: '/fixed-assets' },
        { label: 'Budgets', icon: 'pi-wallet', routerLink: '/budgets' },
        { label: 'Accruals', icon: 'pi-clock', routerLink: '/accruals' },
        { label: 'Prepaid Schedules', icon: 'pi-calendar', routerLink: '/prepaid-schedules' },
        { label: 'Tax', icon: 'pi-percentage', routerLink: '/tax' },
      ],
    },
    {
      label: 'Periods & Currencies',
      icon: 'pi-calendar',
      routerLink: '/period-closing',
      tabs: [
        { label: 'Period Closing Checklist', icon: 'pi-list-check', routerLink: '/period-closing' },
        { label: 'Fiscal Years', icon: 'pi-calendar', routerLink: '/fiscal-years' },
        { label: 'Currencies', icon: 'pi-money-bill', routerLink: '/currencies' },
        { label: 'Exchange Rates', icon: 'pi-percentage', routerLink: '/exchange-rates' },
        { label: 'Currency Revaluation', icon: 'pi-sync', routerLink: '/currency-revaluation' },
      ],
    },
    {
      label: 'Sales Setup',
      icon: 'pi-tags',
      routerLink: '/price-lists',
      tabs: [
        { label: 'Price Lists', icon: 'pi-tags', routerLink: '/price-lists' },
        { label: 'Discounts', icon: 'pi-percentage', routerLink: '/discounts' },
        { label: 'Sales Controls', icon: 'pi-shield', routerLink: '/sales-controls' },
        { label: 'Salespeople', icon: 'pi-user', routerLink: '/salespeople' },
        { label: 'Sales Territories', icon: 'pi-map', routerLink: '/sales-territories' },
        { label: 'Sales Teams', icon: 'pi-users', routerLink: '/sales-teams' },
      ],
    },
    {
      label: 'Accounting Setup',
      icon: 'pi-cog',
      routerLink: '/posting-rules',
      tabs: [
        { label: 'Posting Rules', icon: 'pi-cog', routerLink: '/posting-rules' },
        { label: 'Numbering Sequences', icon: 'pi-hashtag', routerLink: '/numbering-sequences' },
        { label: 'Rounding Rules', icon: 'pi-sliders-h', routerLink: '/rounding-rules' },
        { label: 'Cost Centers', icon: 'pi-sitemap', routerLink: '/cost-centers' },
        { label: 'Profit Centers', icon: 'pi-chart-line', routerLink: '/profit-centers' },
        { label: 'Data Scopes', icon: 'pi-shield', routerLink: '/data-scopes' },
      ],
    },
    {
      label: 'Integrations',
      icon: 'pi-key',
      routerLink: '/integrations',
      tabs: [
        { label: 'Integrations', icon: 'pi-key', routerLink: '/integrations' },
        { label: 'Webhooks', icon: 'pi-send', routerLink: '/webhooks' },
      ],
    },
  ]);

  constructor() {
    this.alerts.refreshBadge();
    this.notifications.refreshBadge();
  }
}
