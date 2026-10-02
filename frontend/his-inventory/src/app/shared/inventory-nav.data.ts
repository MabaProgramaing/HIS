import { NavBadgeKey } from './nav-badge.service';

/**
 * One sidebar link. `permission` is the code the route itself guards; the link is hidden without
 * it, because a menu full of entries that 403 is worse than a shorter menu. `badge` names the queue
 * count this entry shows, when it is a queue.
 */
export interface InventoryNavEntry {
  key: string;
  icon: string;
  routerLink: string;
  permission: string;
  badge?: NavBadgeKey;
}

/**
 * A collapsible section: a heading key and the links under it, in workflow order.
 *
 * A section with no `groupKey` carries no heading, which `gl-module-nav` renders above the
 * collapsible ones and never closes. Only the first section may omit it.
 */
export interface InventoryNavSection {
  groupKey?: string;
  items: InventoryNavEntry[];
}

/**
 * The inventory sidebar as data: the dashboard, then five sections named for the job someone came
 * to do -- what we stock, what we buy, what we move, what we verify, what we watch -- and, inside
 * each, the links in the order the work happens.
 *
 * It was nine sections, which meant a storekeeper scanning for "cycle counts" read nine headings to
 * find the one it was filed under, and headings like Monitoring and Analysis that nobody comes to
 * the sidebar wanting. Fewer, longer groups search better: `gl-module-nav` shows a search box above
 * eight entries, matches a group's own name as a way of asking for the whole group, and rolls up a
 * closed section's badge counts, so depth costs less than breadth here.
 *
 * Sections are explicit rather than implied by "the first link carries the heading", so adding a
 * link in the wrong place cannot silently move a heading, and so a section survives permission
 * filtering as a unit. Badges are declared on the entry, not looked up by route, so the queue an
 * entry counts is visible next to the entry.
 */
export const INVENTORY_NAV_SECTIONS: readonly InventoryNavSection[] = [
  {
    // No heading: this is where the module opens, and a landing page inside a closed group is a
    // landing page nobody finds their way back to.
    items: [
      { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard', permission: 'inventory:dashboard:read' },
    ],
  },
  {
    groupKey: 'navGroup.catalogue',
    items: [
      { key: 'nav.items', icon: 'pi-box', routerLink: '/items', permission: 'inventory:items:read' },
      { key: 'nav.categoriesAndUom', icon: 'pi-tags', routerLink: '/item-master-data', permission: 'inventory:item-categories:read' },
      { key: 'nav.barcodes', icon: 'pi-qrcode', routerLink: '/barcodes', permission: 'inventory:barcodes:read' },
      { key: 'nav.rfid', icon: 'pi-wifi', routerLink: '/rfid', permission: 'inventory:rfid:read' },
      { key: 'nav.warehouses', icon: 'pi-warehouse', routerLink: '/warehouses', permission: 'inventory:warehouses:read' },
      { key: 'nav.suppliers', icon: 'pi-truck', routerLink: '/suppliers', permission: 'inventory:suppliers:read' },
      { key: 'nav.supplierScorecards', icon: 'pi-star', routerLink: '/supplier-scorecards', permission: 'inventory:suppliers:scorecard' },
      { key: 'nav.manufacturers', icon: 'pi-building', routerLink: '/manufacturers', permission: 'inventory:manufacturers:read' },
      { key: 'nav.procedureTemplates', icon: 'pi-list-check', routerLink: '/procedure-templates', permission: 'inventory:procedure-templates:read' },
    ],
  },
  {
    // Buying and receiving were two sections, but they are one errand: the paperwork that brings
    // stock in, from asking for it to matching the invoice against what turned up.
    groupKey: 'navGroup.buying',
    items: [
      { key: 'nav.requisitions', icon: 'pi-file-edit', routerLink: '/requisitions', permission: 'inventory:requisitions:read', badge: 'requisitionsPendingApproval' },
      { key: 'nav.procurementWizard', icon: 'pi-compass', routerLink: '/procurement/wizard', permission: 'inventory:rfqs:write' },
      { key: 'nav.rfqs', icon: 'pi-send', routerLink: '/rfqs', permission: 'inventory:rfqs:read' },
      { key: 'nav.supplierContracts', icon: 'pi-file-edit', routerLink: '/supplier-contracts', permission: 'inventory:contracts:read' },
      { key: 'nav.purchaseOrders', icon: 'pi-shopping-cart', routerLink: '/purchase-orders', permission: 'inventory:purchase-orders:read' },
      { key: 'nav.asns', icon: 'pi-truck', routerLink: '/asns', permission: 'inventory:asn:read', badge: 'asnsAnnounced' },
      { key: 'nav.goodsReceipts', icon: 'pi-inbox', routerLink: '/goods-receipts', permission: 'inventory:goods-receipts:read', badge: 'receiptsAwaitingInspection' },
      { key: 'nav.qualityInspections', icon: 'pi-verified', routerLink: '/quality-inspections', permission: 'inventory:inspect:read', badge: 'receiptsAwaitingInspection' },
      { key: 'nav.quarantine', icon: 'pi-ban', routerLink: '/quarantine', permission: 'inventory:inspect:read' },
      { key: 'nav.supplierReturns', icon: 'pi-replay', routerLink: '/supplier-returns', permission: 'inventory:supplier-returns:read' },
      { key: 'nav.invoiceMatching', icon: 'pi-file-check', routerLink: '/invoice-matching', permission: 'inventory:invoice-matching:read' },
    ],
  },
  {
    // Stock moving out and stock staying stocked: the shortage and expiry reports are here rather
    // than under a Monitoring heading because they are read to decide a transfer or an issue.
    groupKey: 'navGroup.stockOperations',
    items: [
      { key: 'nav.issues', icon: 'pi-arrow-up-right', routerLink: '/issues', permission: 'inventory:issues:read' },
      { key: 'nav.departmentRequisitions', icon: 'pi-file-import', routerLink: '/department-requisitions', permission: 'inventory:department-requisitions:read', badge: 'departmentRequisitionsPending' },
      { key: 'nav.picking', icon: 'pi-shopping-bag', routerLink: '/pick-lists', permission: 'inventory:picking:read', badge: 'pickListsOpen' },
      { key: 'nav.pickingPolicies', icon: 'pi-sort-amount-down', routerLink: '/picking-policies', permission: 'inventory:picking-policies:read' },
      { key: 'nav.stockTransfers', icon: 'pi-truck', routerLink: '/stock-transfers', permission: 'inventory:transfers:read', badge: 'transfersInTransit' },
      { key: 'nav.warehouseTransfers', icon: 'pi-arrow-right-arrow-left', routerLink: '/warehouse-transfers', permission: 'inventory:transfers:read' },
      { key: 'nav.reservations', icon: 'pi-bookmark', routerLink: '/reservations', permission: 'inventory:reservations:read' },
      { key: 'nav.replenishment', icon: 'pi-chart-line', routerLink: '/replenishment', permission: 'inventory:parlevels:read' },
      { key: 'nav.warehouseShortages', icon: 'pi-exclamation-triangle', routerLink: '/warehouse-shortages', permission: 'inventory:reports:read', badge: 'lowStockScopes' },
      { key: 'nav.expiringStock', icon: 'pi-calendar-times', routerLink: '/expiring-stock', permission: 'inventory:reports:read', badge: 'expiringLots' },
      { key: 'nav.coldChain', icon: 'pi-sun', routerLink: '/cold-chain', permission: 'inventory:coldchain:read' },
      { key: 'nav.consignment', icon: 'pi-handshake', routerLink: '/consignment', permission: 'inventory:consignment:read' },
    ],
  },
  {
    // Everything that reconciles the record against the shelf, and the two trails that prove what
    // happened when it did not match.
    groupKey: 'navGroup.audits',
    items: [
      { key: 'nav.cycleCounts', icon: 'pi-list-check', routerLink: '/cycle-counts', permission: 'inventory:cycle-counts:read', badge: 'cycleCountsOpen' },
      { key: 'nav.adjustments', icon: 'pi-sliders-h', routerLink: '/adjustments', permission: 'inventory:adjustments:read' },
      { key: 'nav.returns', icon: 'pi-undo', routerLink: '/returns', permission: 'inventory:returns:read' },
      { key: 'nav.disposals', icon: 'pi-trash', routerLink: '/disposals', permission: 'inventory:disposals:read' },
      { key: 'nav.recalls', icon: 'pi-megaphone', routerLink: '/recalls', permission: 'inventory:recalls:read', badge: 'recallsActive' },
      { key: 'nav.traceExplorer', icon: 'pi-sitemap', routerLink: '/trace', permission: 'inventory:stock-lots:read' },
      { key: 'nav.activityLog', icon: 'pi-history', routerLink: '/audit-log', permission: 'audit:log:read' },
    ],
  },
  {
    groupKey: 'navGroup.insights',
    items: [
      { key: 'nav.stockOverview', icon: 'pi-chart-bar', routerLink: '/stock-overview', permission: 'inventory:reports:read' },
      { key: 'nav.analytics', icon: 'pi-chart-line', routerLink: '/analytics', permission: 'inventory:analytics:read' },
      { key: 'nav.classification', icon: 'pi-sort-amount-down', routerLink: '/classification', permission: 'inventory:classification:read' },
      { key: 'nav.consumptionReport', icon: 'pi-user', routerLink: '/consumption-report', permission: 'inventory:patient-consumption:read' },
      { key: 'nav.stockValuation', icon: 'pi-wallet', routerLink: '/stock-valuation', permission: 'inventory:cost:view' },
      { key: 'nav.ledger', icon: 'pi-book', routerLink: '/ledger', permission: 'inventory:ledger:read' },
      { key: 'nav.specReports', icon: 'pi-chart-bar', routerLink: '/spec-reports', permission: 'inventory:reports:read' },
      { key: 'nav.reportsHub', icon: 'pi-folder-open', routerLink: '/reports', permission: 'module:inventory' },
      { key: 'nav.integration', icon: 'pi-sync', routerLink: '/integration', permission: 'inventory:integration:read' },
      { key: 'nav.alertRules', icon: 'pi-bell', routerLink: '/alert-rules', permission: 'inventory:alert-rules:read' },
    ],
  },
];
