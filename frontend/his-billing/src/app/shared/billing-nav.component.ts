import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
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
  template: `
    <gl-module-nav
      [items]="items()"
      [searchPlaceholder]="searchText().placeholder"
      [noResultsLabel]="searchText().noResults"
      [clearLabel]="searchText().clear"
    />
  `,
})
export class BillingNavComponent {
  private readonly alerts = inject(BillingAlertsService);
  private readonly notifications = inject(BillingNotificationsService);
  private readonly translate = inject(TranslateService);

  protected readonly searchText = computed(() => {
    this.translate.currentLang();
    return {
      placeholder: this.translate.instant('navSearch.placeholder'),
      noResults: this.translate.instant('navSearch.noResults'),
      clear: this.translate.instant('navSearch.clear'),
    };
  });

  // Ordered by how often an accounts team opens them in a working day: the dashboard and its inbox,
  // then selling and buying, then the ledger and cash, then the statements, and last the setup
  // screens that are touched once and left alone.
  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Reading currentLang() re-runs this on a language switch.
    this.translate.currentLang();
    const t = (key: string): string => this.translate.instant(key);
    return [
    {
      label: t('nav.overview'),
      icon: 'pi-chart-bar',
      routerLink: '/dashboard',
      badge: this.alerts.total() + this.notifications.unread(),
      tabs: [
        { label: t('nav.financialDashboard'), icon: 'pi-chart-bar', routerLink: '/dashboard' },
        { label: t('nav.alerts'), icon: 'pi-bell', routerLink: '/alerts' },
        { label: t('nav.notifications'), icon: 'pi-inbox', routerLink: '/notifications' },
      ],
    },
    {
      label: t('nav.sales'),
      icon: 'pi-file',
      routerLink: '/sales-invoices',
      tabs: [
        { label: t('nav.salesInvoices'), icon: 'pi-file', routerLink: '/sales-invoices' },
        { label: t('nav.patientCharges'), icon: 'pi-receipt', routerLink: '/patient-charges' },
        { label: t('nav.customers'), icon: 'pi-users', routerLink: '/customers' },
        { label: t('nav.customerPayments'), icon: 'pi-wallet', routerLink: '/customer-payments' },
        { label: t('nav.quotations'), icon: 'pi-file-edit', routerLink: '/quotations' },
        { label: t('nav.salesOrders'), icon: 'pi-shopping-cart', routerLink: '/sales-orders' },
        { label: t('nav.deliveryNotes'), icon: 'pi-truck', routerLink: '/delivery-notes' },
        { label: t('nav.recurringInvoices'), icon: 'pi-replay', routerLink: '/recurring-invoices' },
      ],
    },
    {
      label: t('nav.purchasing'),
      icon: 'pi-file-import',
      routerLink: '/purchase-invoices',
      tabs: [
        { label: t('nav.purchaseInvoices'), icon: 'pi-file-import', routerLink: '/purchase-invoices' },
        { label: t('nav.suppliers'), icon: 'pi-truck', routerLink: '/suppliers' },
        { label: t('nav.supplierPayments'), icon: 'pi-wallet', routerLink: '/supplier-payments' },
        { label: t('nav.landedCosts'), icon: 'pi-truck', routerLink: '/landed-costs' },
      ],
    },
    {
      label: t('nav.generalLedger'),
      icon: 'pi-book',
      routerLink: '/journal-entries',
      tabs: [
        { label: t('nav.journalEntries'), icon: 'pi-book', routerLink: '/journal-entries' },
        { label: t('nav.chartOfAccounts'), icon: 'pi-sitemap', routerLink: '/accounts' },
        { label: t('nav.recurringJournals'), icon: 'pi-replay', routerLink: '/recurring-journals' },
        { label: t('nav.intercompanyConsolidation'), icon: 'pi-sitemap', routerLink: '/intercompany' },
      ],
    },
    {
      label: t('nav.treasury'),
      icon: 'pi-building-columns',
      routerLink: '/bank-accounts',
      tabs: [
        { label: t('nav.bankAccounts'), icon: 'pi-building-columns', routerLink: '/bank-accounts' },
        { label: t('nav.bankReconciliation'), icon: 'pi-check-circle', routerLink: '/bank-reconciliations' },
        { label: t('nav.pettyCash'), icon: 'pi-wallet', routerLink: '/petty-cash' },
        { label: t('nav.cheques'), icon: 'pi-file', routerLink: '/cheques' },
        { label: t('nav.cashForecast'), icon: 'pi-chart-line', routerLink: '/cash-forecast' },
      ],
    },
    {
      label: t('nav.financialStatements'),
      icon: 'pi-chart-line',
      routerLink: '/trial-balance',
      tabs: [
        { label: t('nav.trialBalance'), icon: 'pi-chart-bar', routerLink: '/trial-balance' },
        { label: t('nav.balanceSheet'), icon: 'pi-book', routerLink: '/balance-sheet' },
        { label: t('nav.incomeStatement'), icon: 'pi-chart-line', routerLink: '/income-statement' },
        { label: t('nav.cashFlowStatement'), icon: 'pi-wallet', routerLink: '/cash-flow-statement' },
        { label: t('nav.changesInEquity'), icon: 'pi-chart-line', routerLink: '/statement-of-changes-in-equity' },
        { label: t('nav.profitability'), icon: 'pi-percentage', routerLink: '/profitability' },
      ],
    },
    {
      label: t('nav.agingReconciliation'),
      icon: 'pi-check-circle',
      routerLink: '/ar-aging',
      tabs: [
        { label: t('nav.arAging'), icon: 'pi-users', routerLink: '/ar-aging' },
        { label: t('nav.apAging'), icon: 'pi-truck', routerLink: '/ap-aging' },
        { label: t('nav.arReconciliation'), icon: 'pi-check-circle', routerLink: '/ar-reconciliation' },
        { label: t('nav.apReconciliation'), icon: 'pi-check-circle', routerLink: '/ap-reconciliation' },
        { label: t('nav.taxReconciliation'), icon: 'pi-check-circle', routerLink: '/tax-reconciliation' },
        { label: t('nav.reconciliationCenter'), icon: 'pi-th-large', routerLink: '/reconciliation-center' },
      ],
    },
    {
      label: t('nav.assetsBudgets'),
      icon: 'pi-box',
      routerLink: '/fixed-assets',
      tabs: [
        { label: t('nav.fixedAssets'), icon: 'pi-box', routerLink: '/fixed-assets' },
        { label: t('nav.budgets'), icon: 'pi-wallet', routerLink: '/budgets' },
        { label: t('nav.accruals'), icon: 'pi-clock', routerLink: '/accruals' },
        { label: t('nav.prepaidSchedules'), icon: 'pi-calendar', routerLink: '/prepaid-schedules' },
        { label: t('nav.tax'), icon: 'pi-percentage', routerLink: '/tax' },
      ],
    },
    {
      label: t('nav.periodsCurrencies'),
      icon: 'pi-calendar',
      routerLink: '/period-closing',
      tabs: [
        { label: t('nav.periodClosingChecklist'), icon: 'pi-list-check', routerLink: '/period-closing' },
        { label: t('nav.fiscalYears'), icon: 'pi-calendar', routerLink: '/fiscal-years' },
        { label: t('nav.currencies'), icon: 'pi-money-bill', routerLink: '/currencies' },
        { label: t('nav.exchangeRates'), icon: 'pi-percentage', routerLink: '/exchange-rates' },
        { label: t('nav.currencyRevaluation'), icon: 'pi-sync', routerLink: '/currency-revaluation' },
      ],
    },
    {
      label: t('nav.salesSetup'),
      icon: 'pi-tags',
      routerLink: '/price-lists',
      tabs: [
        { label: t('nav.priceLists'), icon: 'pi-tags', routerLink: '/price-lists' },
        { label: t('nav.discounts'), icon: 'pi-percentage', routerLink: '/discounts' },
        { label: t('nav.salesControls'), icon: 'pi-shield', routerLink: '/sales-controls' },
        { label: t('nav.salespeople'), icon: 'pi-user', routerLink: '/salespeople' },
        { label: t('nav.salesTerritories'), icon: 'pi-map', routerLink: '/sales-territories' },
        { label: t('nav.salesTeams'), icon: 'pi-users', routerLink: '/sales-teams' },
      ],
    },
    {
      label: t('nav.accountingSetup'),
      icon: 'pi-cog',
      routerLink: '/posting-rules',
      tabs: [
        { label: t('nav.postingRules'), icon: 'pi-cog', routerLink: '/posting-rules' },
        { label: t('nav.numberingSequences'), icon: 'pi-hashtag', routerLink: '/numbering-sequences' },
        { label: t('nav.roundingRules'), icon: 'pi-sliders-h', routerLink: '/rounding-rules' },
        { label: t('nav.costCenters'), icon: 'pi-sitemap', routerLink: '/cost-centers' },
        { label: t('nav.profitCenters'), icon: 'pi-chart-line', routerLink: '/profit-centers' },
        { label: t('nav.dataScopes'), icon: 'pi-shield', routerLink: '/data-scopes' },
      ],
    },
    {
      label: t('nav.integrations'),
      icon: 'pi-key',
      routerLink: '/integrations',
      tabs: [
        { label: t('nav.integrations'), icon: 'pi-key', routerLink: '/integrations' },
        { label: t('nav.webhooks'), icon: 'pi-send', routerLink: '/webhooks' },
      ],
    },
  ];
  });

  constructor() {
    this.alerts.refreshBadge();
    this.notifications.refreshBadge();
  }
}
