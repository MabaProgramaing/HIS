import { NavBadgeKey } from './nav-badge.service';

/**
 * One page in the sidebar. `permission` is the code the route itself guards; the entry is hidden
 * without it, because a menu full of entries that 403 is worse than a shorter menu. `badge` names
 * the queue count this entry shows, when it is a queue.
 */
export interface InventoryNavEntry {
  key: string;
  icon: string;
  routerLink: string;
  permission: string;
  badge?: NavBadgeKey;
}

/**
 * A family of pages that share one sidebar row and are drawn as a tab bar across the top of
 * whichever of them is open, so an errand costs the sidebar one row instead of one per screen.
 *
 * `tabs` is in the order the work happens -- a receipt is inspected before it is quarantined, and
 * quarantined before it goes back to the supplier -- so the bar reads left to right as the process
 * someone is in the middle of. The row opens the first tab the caller may actually see, which is
 * not always the first one listed.
 */
export interface InventoryNavFamily {
  key: string;
  icon: string;
  tabs: InventoryNavEntry[];
}

/** A row is either a page on its own or a family of them. */
export type InventoryNavRow = InventoryNavEntry | InventoryNavFamily;

export function isFamily(row: InventoryNavRow): row is InventoryNavFamily {
  return 'tabs' in row;
}

/**
 * The inventory sidebar as data: the dashboard, then eleven families named for the job someone came
 * to do, each holding the screens that job runs through.
 *
 * It was 50 rows under six headings, which meant a storekeeper looking for quarantine read six
 * headings to work out which bucket it had been filed under. Eleven families need no headings at
 * all: `gl-module-nav` shows its search box above eight rows, and its `searchItems` expands a
 * family into whichever of its tabs matches, so typing "quarantine" still lands on quarantine
 * rather than on the Receiving row above it. Fewer rows plus type-to-jump beats grouped breadth.
 *
 * Headings are therefore gone on purpose, not forgotten. A family label is the only grouping left,
 * and unlike a heading it is something a user can click.
 *
 * Every one of the original 50 entries survives as a tab. None was dropped, and no permission
 * changed: each tab carries the code its own route already guards, so a tab the nav shows is a page
 * the route will open, and the route still refuses a typed URL regardless of what the nav rendered.
 */
export const INVENTORY_NAV_ROWS: readonly InventoryNavRow[] = [
  // Where the module opens, and the one row that is not a family.
  { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard', permission: 'inventory:dashboard:read' },
  // The building itself, shared with the EMR: where every department and store physically is.
  { key: 'nav.hospitalMap', icon: 'pi-map', routerLink: '/hospital-map', permission: 'facility:map:read' },

  {
    key: 'navHub.catalogue',
    icon: 'pi-box',
    tabs: [
      { key: 'nav.items', icon: 'pi-box', routerLink: '/items', permission: 'inventory:items:read' },
      { key: 'nav.categoriesAndUom', icon: 'pi-tags', routerLink: '/item-master-data', permission: 'inventory:item-categories:read' },
      { key: 'nav.barcodes', icon: 'pi-qrcode', routerLink: '/barcodes', permission: 'inventory:barcodes:read' },
      { key: 'nav.rfid', icon: 'pi-wifi', routerLink: '/rfid', permission: 'inventory:rfid:read' },
      { key: 'nav.procedureTemplates', icon: 'pi-list-check', routerLink: '/procedure-templates', permission: 'inventory:procedure-templates:read' },
    ],
  },
  {
    // Who supplies it, and how well: onboard, agree terms, measure, and know who made the thing.
    key: 'navHub.supplyBase',
    icon: 'pi-truck',
    tabs: [
      { key: 'nav.suppliers', icon: 'pi-truck', routerLink: '/suppliers', permission: 'inventory:suppliers:read' },
      { key: 'nav.supplierContracts', icon: 'pi-file-edit', routerLink: '/supplier-contracts', permission: 'inventory:contracts:read' },
      { key: 'nav.supplierScorecards', icon: 'pi-star', routerLink: '/supplier-scorecards', permission: 'inventory:suppliers:scorecard' },
      { key: 'nav.manufacturers', icon: 'pi-building', routerLink: '/manufacturers', permission: 'inventory:manufacturers:read' },
    ],
  },
  {
    // Asking to buy, through to the order. These are purchase requisitions -- a demand document
    // that never moves stock. A ward asking the store for stock it already holds is a different
    // document with a different lifecycle and a disjoint set of roles; it lives under Fulfilment.
    key: 'navHub.procurement',
    icon: 'pi-shopping-cart',
    tabs: [
      { key: 'nav.requisitions', icon: 'pi-file-edit', routerLink: '/requisitions', permission: 'inventory:requisitions:read', badge: 'requisitionsPendingApproval' },
      { key: 'nav.procurementWizard', icon: 'pi-compass', routerLink: '/procurement/wizard', permission: 'inventory:rfqs:write' },
      { key: 'nav.rfqs', icon: 'pi-send', routerLink: '/rfqs', permission: 'inventory:rfqs:read' },
      { key: 'nav.purchaseOrders', icon: 'pi-shopping-cart', routerLink: '/purchase-orders', permission: 'inventory:purchase-orders:read' },
    ],
  },
  {
    // Announced, received, inspected, held, sent back, paid. Quarantine sits here rather than with
    // the stock reports because it shares inspect:read with inspections and is the state an
    // inspection puts stock into -- it is part of arriving, not part of holding.
    key: 'navHub.receiving',
    icon: 'pi-inbox',
    tabs: [
      { key: 'nav.asns', icon: 'pi-truck', routerLink: '/asns', permission: 'inventory:asn:read', badge: 'asnsAnnounced' },
      { key: 'nav.goodsReceipts', icon: 'pi-inbox', routerLink: '/goods-receipts', permission: 'inventory:goods-receipts:read', badge: 'receiptsAwaitingInspection' },
      { key: 'nav.qualityInspections', icon: 'pi-verified', routerLink: '/quality-inspections', permission: 'inventory:inspect:read', badge: 'receiptsAwaitingInspection' },
      { key: 'nav.quarantine', icon: 'pi-ban', routerLink: '/quarantine', permission: 'inventory:inspect:read' },
      { key: 'nav.supplierReturns', icon: 'pi-replay', routerLink: '/supplier-returns', permission: 'inventory:supplier-returns:read' },
      { key: 'nav.invoiceMatching', icon: 'pi-file-check', routerLink: '/invoice-matching', permission: 'inventory:invoice-matching:read' },
    ],
  },
  {
    // A ward asks, the store picks, the stock is issued. The policy that governs picking sits with
    // the picking it governs.
    key: 'navHub.fulfilment',
    icon: 'pi-arrow-up-right',
    tabs: [
      { key: 'nav.departmentRequisitions', icon: 'pi-file-import', routerLink: '/department-requisitions', permission: 'inventory:department-requisitions:read', badge: 'departmentRequisitionsPending' },
      { key: 'nav.picking', icon: 'pi-shopping-bag', routerLink: '/pick-lists', permission: 'inventory:picking:read', badge: 'pickListsOpen' },
      { key: 'nav.issues', icon: 'pi-arrow-up-right', routerLink: '/issues', permission: 'inventory:issues:read' },
      { key: 'nav.pickingPolicies', icon: 'pi-sort-amount-down', routerLink: '/picking-policies', permission: 'inventory:picking-policies:read' },
    ],
  },
  {
    // Moving stock between places, and the places themselves. Warehouses is master data, but the
    // question it answers at the point of use is "where can this go", which is this errand.
    key: 'navHub.stockMovement',
    icon: 'pi-arrow-right-arrow-left',
    tabs: [
      { key: 'nav.stockTransfers', icon: 'pi-truck', routerLink: '/stock-transfers', permission: 'inventory:transfers:read', badge: 'transfersInTransit' },
      { key: 'nav.warehouseTransfers', icon: 'pi-arrow-right-arrow-left', routerLink: '/warehouse-transfers', permission: 'inventory:transfers:read' },
      { key: 'nav.reservations', icon: 'pi-bookmark', routerLink: '/reservations', permission: 'inventory:reservations:read' },
      { key: 'nav.warehouses', icon: 'pi-warehouse', routerLink: '/warehouses', permission: 'inventory:warehouses:read' },
    ],
  },
  {
    // What is on hand, and the four reasons it stops being enough: too little, too old, too warm,
    // not ours.
    key: 'navHub.stockHealth',
    icon: 'pi-chart-bar',
    tabs: [
      { key: 'nav.stockOverview', icon: 'pi-chart-bar', routerLink: '/stock-overview', permission: 'inventory:reports:read' },
      { key: 'nav.replenishment', icon: 'pi-chart-line', routerLink: '/replenishment', permission: 'inventory:parlevels:read' },
      { key: 'nav.warehouseShortages', icon: 'pi-exclamation-triangle', routerLink: '/warehouse-shortages', permission: 'inventory:reports:read', badge: 'lowStockScopes' },
      { key: 'nav.expiringStock', icon: 'pi-calendar-times', routerLink: '/expiring-stock', permission: 'inventory:reports:read', badge: 'expiringLots' },
      { key: 'nav.coldChain', icon: 'pi-sun', routerLink: '/cold-chain', permission: 'inventory:coldchain:read' },
      { key: 'nav.consignment', icon: 'pi-handshake', routerLink: '/consignment', permission: 'inventory:consignment:read' },
    ],
  },
  {
    // Everything that reconciles the record against the shelf, and what to do when it does not match.
    key: 'navHub.countsAndCorrections',
    icon: 'pi-list-check',
    tabs: [
      { key: 'nav.cycleCounts', icon: 'pi-list-check', routerLink: '/cycle-counts', permission: 'inventory:cycle-counts:read', badge: 'cycleCountsOpen' },
      { key: 'nav.adjustments', icon: 'pi-sliders-h', routerLink: '/adjustments', permission: 'inventory:adjustments:read' },
      { key: 'nav.returns', icon: 'pi-undo', routerLink: '/returns', permission: 'inventory:returns:read' },
      { key: 'nav.disposals', icon: 'pi-trash', routerLink: '/disposals', permission: 'inventory:disposals:read' },
      { key: 'nav.recalls', icon: 'pi-megaphone', routerLink: '/recalls', permission: 'inventory:recalls:read', badge: 'recallsActive' },
    ],
  },
  {
    // The two trails that prove what happened. audit:log:read is not an inventory:* code -- the
    // activity log belongs to the platform, and is shown here because this is where someone asks
    // the question it answers.
    key: 'navHub.traceability',
    icon: 'pi-sitemap',
    tabs: [
      { key: 'nav.traceExplorer', icon: 'pi-sitemap', routerLink: '/trace', permission: 'inventory:stock-lots:read' },
      { key: 'nav.activityLog', icon: 'pi-history', routerLink: '/audit-log', permission: 'audit:log:read' },
    ],
  },
  {
    // The bespoke analysis screens, and the server-driven report catalogue beside them. The hub is
    // not a duplicate of these tabs: it lists whatever reports the caller is registered for, with
    // their saved filter sets, CSV in both languages and print.
    key: 'navHub.reports',
    icon: 'pi-chart-line',
    tabs: [
      { key: 'nav.analytics', icon: 'pi-chart-line', routerLink: '/analytics', permission: 'inventory:analytics:read' },
      { key: 'nav.classification', icon: 'pi-sort-amount-down', routerLink: '/classification', permission: 'inventory:classification:read' },
      { key: 'nav.consumptionReport', icon: 'pi-user', routerLink: '/consumption-report', permission: 'inventory:patient-consumption:read' },
      { key: 'nav.stockValuation', icon: 'pi-wallet', routerLink: '/stock-valuation', permission: 'inventory:cost:view' },
      { key: 'nav.ledger', icon: 'pi-book', routerLink: '/ledger', permission: 'inventory:ledger:read' },
      { key: 'nav.specReports', icon: 'pi-chart-bar', routerLink: '/spec-reports', permission: 'inventory:reports:read' },
      { key: 'nav.reportsHub', icon: 'pi-folder-open', routerLink: '/reports', permission: 'module:inventory' },
    ],
  },
  {
    key: 'navHub.settings',
    icon: 'pi-cog',
    tabs: [
      { key: 'nav.alertRules', icon: 'pi-bell', routerLink: '/alert-rules', permission: 'inventory:alert-rules:read' },
      { key: 'nav.integration', icon: 'pi-sync', routerLink: '/integration', permission: 'inventory:integration:read' },
    ],
  },
];
