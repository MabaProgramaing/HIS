/**
 * One page in the sidebar.
 *
 * `permission` is the code the page's own primary GET requires on the server, read off the query
 * behind that endpoint rather than guessed from the page's name -- the sidebar used to filter
 * nothing at all, and the comment explaining why said the risk was exactly that: "guessing one
 * wrong hides a page from someone who needs it". So each code below was traced
 * page -> service method -> endpoint -> controller action -> the query's `PermissionCode`.
 *
 * `null` means the page is reachable by anyone who can open the module, and is used only where the
 * server genuinely asks for nothing more than `module:pharmacy`.
 */
export interface PharmacyNavEntry {
  key: string;
  icon: string;
  routerLink: string;
  permission: string | null;
}

/**
 * A family of pages sharing one sidebar row, drawn as a tab bar across the top of whichever of them
 * is open. `tabs` runs in the order the work happens.
 */
export interface PharmacyNavFamily {
  key: string;
  icon: string;
  tabs: PharmacyNavEntry[];
}

export type PharmacyNavRow = PharmacyNavEntry | PharmacyNavFamily;

export function isFamily(row: PharmacyNavRow): row is PharmacyNavFamily {
  return 'tabs' in row;
}

/**
 * The pharmacy sidebar: the dashboard, eleven families, and the handheld hub.
 *
 * It was 56 rows under four headings -- and before that 34 of them under one heading called
 * Overview, which is to say a flat list of 34 with a label on top. Families replace the headings:
 * `gl-module-nav` expands a family into whichever of its tabs matches a search, so typing
 * "custody" still lands on the controlled custody chain rather than on the row above it.
 *
 * Two pages that had no sidebar entry at all are adopted here and become reachable: the queue board
 * (previously only a link inside the queue) and the dispense/issue reconciliation report, which was
 * reachable only through the reports hub's own list. The handheld hub keeps its own row and no tabs
 * -- it is a scan-first screen for a 4-inch device, and a tab bar across it would be furniture.
 */
export const PHARMACY_NAV_ROWS: readonly PharmacyNavRow[] = [
  // The module opens here, and the root path redirects to it. There is no `pharmacy:dashboard:read`
  // in the catalogue, so gating this on any feature code would meet a technician who lacks that
  // feature with /access-denied as their first impression of the module.
  { key: 'nav.dashboard', icon: 'pi-home', routerLink: '/dashboard', permission: null },

  {
    // An order arrives, is checked, is filled, is handed over.
    key: 'navHub.dispensingQueue',
    icon: 'pi-list-check',
    tabs: [
      { key: 'nav.queue', icon: 'pi-list-check', routerLink: '/queue', permission: 'pharmacy:orders:read' },
      { key: 'nav.queueBoard', icon: 'pi-table', routerLink: '/queue/board', permission: 'pharmacy:orders:read' },
      { key: 'nav.cycleFill', icon: 'pi-sync', routerLink: '/cycle-fill', permission: 'pharmacy:orders:read' },
      { key: 'nav.doses', icon: 'pi-inbox', routerLink: '/doses', permission: 'pharmacy:doses:read' },
      { key: 'nav.acceptance', icon: 'pi-check-square', routerLink: '/acceptance', permission: 'pharmacy:acceptance:read' },
    ],
  },
  {
    // Everything that happens at the counter and at the point of leaving.
    key: 'navHub.patientHandoff',
    icon: 'pi-id-card',
    tabs: [
      { key: 'nav.outpatient', icon: 'pi-id-card', routerLink: '/outpatient', permission: 'pharmacy:outpatient:read' },
      { key: 'nav.authorizations', icon: 'pi-verified', routerLink: '/authorizations', permission: 'pharmacy:authorizations:read' },
      { key: 'nav.pickup', icon: 'pi-ticket', routerLink: '/pickup', permission: 'pharmacy:pickup:read' },
      { key: 'nav.patientLeaflets', icon: 'pi-file', routerLink: '/pickup/leaflets', permission: 'pharmacy:counseling:read' },
      { key: 'nav.discharge', icon: 'pi-sign-out', routerLink: '/discharge', permission: 'pharmacy:discharge:read' },
    ],
  },
  {
    // Preparing a dose that does not come out of a box: the formula, the protocol, the room.
    key: 'navHub.compounding',
    icon: 'pi-percentage',
    tabs: [
      { key: 'nav.compounding', icon: 'pi-percentage', routerLink: '/compounding', permission: 'pharmacy:compounding:read' },
      { key: 'nav.formulas', icon: 'pi-file-edit', routerLink: '/formulas', permission: 'pharmacy:compounding:read' },
      { key: 'nav.protocols', icon: 'pi-sitemap', routerLink: '/protocols', permission: 'pharmacy:oncology-protocols:read' },
      { key: 'nav.nutritionProfiles', icon: 'pi-calculator', routerLink: '/nutrition-profiles', permission: 'pharmacy:compounding:read' },
      { key: 'nav.cleanRoom', icon: 'pi-cloud', routerLink: '/clean-room', permission: 'pharmacy:environment:read' },
    ],
  },
  {
    // The pharmacist's clinical work on a patient rather than on an order.
    key: 'navHub.clinical',
    icon: 'pi-user',
    tabs: [
      { key: 'nav.patientMedications', icon: 'pi-user', routerLink: '/patient-medications', permission: 'pharmacy:orders:read' },
      { key: 'nav.reconciliation', icon: 'pi-sync', routerLink: '/reconciliation', permission: 'pharmacy:reconciliation:read' },
      { key: 'nav.interventions', icon: 'pi-comments', routerLink: '/interventions', permission: 'pharmacy:interventions:read' },
      { key: 'nav.stewardship', icon: 'pi-shield', routerLink: '/stewardship', permission: 'pharmacy:stewardship:read' },
      { key: 'nav.alertFatigue', icon: 'pi-bell-slash', routerLink: '/cds/alert-fatigue', permission: 'pharmacy:cds:read' },
    ],
  },
  {
    // The register, the custody chain, and what is destroyed -- one errand, legally speaking.
    key: 'navHub.controlled',
    icon: 'pi-lock',
    tabs: [
      { key: 'nav.controlled', icon: 'pi-lock', routerLink: '/controlled', permission: 'pharmacy:controlled:read' },
      { key: 'nav.custody', icon: 'pi-key', routerLink: '/controlled/custody', permission: 'pharmacy:controlled:read' },
      { key: 'nav.controlledStatement', icon: 'pi-file-check', routerLink: '/controlled/statement', permission: 'pharmacy:controlled:read' },
      { key: 'nav.destruction', icon: 'pi-trash', routerLink: '/destruction', permission: 'pharmacy:destruction:read' },
      { key: 'nav.wasteReport', icon: 'pi-chart-bar', routerLink: '/destruction/waste-report', permission: 'pharmacy:destruction:read' },
    ],
  },
  {
    // Not enough of it, too old, or being taken off the shelf.
    key: 'navHub.supply',
    icon: 'pi-exclamation-triangle',
    tabs: [
      { key: 'nav.shortages', icon: 'pi-exclamation-triangle', routerLink: '/shortages', permission: 'pharmacy:shortages:read' },
      { key: 'nav.stockOut', icon: 'pi-ban', routerLink: '/worklists/stock-out', permission: 'pharmacy:stock:read' },
      { key: 'nav.lowStock', icon: 'pi-arrow-down', routerLink: '/worklists/low-stock', permission: 'pharmacy:stock:read' },
      { key: 'nav.nearExpiry', icon: 'pi-clock', routerLink: '/worklists/near-expiry', permission: 'pharmacy:stock:read' },
      { key: 'nav.replenishment', icon: 'pi-shopping-cart', routerLink: '/replenishment', permission: 'pharmacy:replenishment:read' },
      { key: 'nav.recalls', icon: 'pi-undo', routerLink: '/recalls', permission: 'pharmacy:recalls:read' },
    ],
  },
  {
    // Medicine held outside the pharmacy: on a ward, in a kit, in a fridge, at a location.
    key: 'navHub.floorStock',
    icon: 'pi-th-large',
    tabs: [
      { key: 'nav.floorStock', icon: 'pi-th-large', routerLink: '/floor-stock', permission: 'pharmacy:floor-stock:read' },
      { key: 'nav.floorStockLists', icon: 'pi-list-check', routerLink: '/floor-stock/lists', permission: 'pharmacy:floor-stock:read' },
      { key: 'nav.kits', icon: 'pi-briefcase', routerLink: '/kits', permission: 'pharmacy:kits:read' },
      { key: 'nav.coldChain', icon: 'pi-sun', routerLink: '/cold-chain', permission: 'pharmacy:cold-chain:read' },
      { key: 'nav.locations', icon: 'pi-building', routerLink: '/locations', permission: 'pharmacy:locations:read' },
    ],
  },
  {
    // What may be prescribed, what we actually stock against it, and what may stand in for it.
    key: 'navHub.formulary',
    icon: 'pi-book',
    tabs: [
      { key: 'nav.medications', icon: 'pi-book', routerLink: '/medications', permission: 'pharmacy:medications:read' },
      { key: 'nav.products', icon: 'pi-box', routerLink: '/products', permission: 'pharmacy:products:read' },
      { key: 'nav.formulary', icon: 'pi-verified', routerLink: '/formulary', permission: 'pharmacy:formulary:read' },
      { key: 'nav.formularyCommittee', icon: 'pi-users', routerLink: '/formulary/committee', permission: 'pharmacy:formulary:read' },
      { key: 'nav.alternatives', icon: 'pi-arrow-right-arrow-left', routerLink: '/alternatives', permission: 'pharmacy:formulary:read' },
    ],
  },
  {
    // The rules each step of the work runs under.
    key: 'navHub.dispensingPolicies',
    icon: 'pi-sliders-h',
    tabs: [
      { key: 'nav.dispensingPolicies', icon: 'pi-sliders-h', routerLink: '/settings/dispensing', permission: 'pharmacy:dispensing:read' },
      { key: 'nav.receivingPolicies', icon: 'pi-inbox', routerLink: '/settings/receiving', permission: 'pharmacy:acceptance:read' },
      { key: 'nav.counterPolicies', icon: 'pi-comments', routerLink: '/settings/counter', permission: 'pharmacy:counseling:read' },
      { key: 'nav.substitutionRules', icon: 'pi-sliders-v', routerLink: '/settings/substitution', permission: 'pharmacy:substitution:read' },
      { key: 'nav.parameterPolicies', icon: 'pi-calculator', routerLink: '/settings/parameter-policies', permission: 'pharmacy:dose-calculations:read' },
      { key: 'nav.routing', icon: 'pi-directions', routerLink: '/settings/routing', permission: 'pharmacy:routing:read' },
    ],
  },
  {
    // The guard rails and who is allowed past them.
    key: 'navHub.safetyAndGovernance',
    icon: 'pi-shield',
    tabs: [
      { key: 'nav.highAlert', icon: 'pi-exclamation-triangle', routerLink: '/settings/high-alert', permission: 'pharmacy:high-alert:read' },
      { key: 'nav.decisionSupport', icon: 'pi-shield', routerLink: '/settings/decision-support', permission: 'pharmacy:cds:read' },
      // The settings page this replaces gated this card on `pharmacy:labels:govern`, which exists
      // nowhere in the backend -- so no role could hold it and the card was invisible to everyone.
      // The real code behind the page's own GET is label-templates:read.
      { key: 'nav.labelTemplates', icon: 'pi-tag', routerLink: '/settings/label-templates', permission: 'pharmacy:label-templates:read' },
      { key: 'nav.credentials', icon: 'pi-id-card', routerLink: '/settings/credentials', permission: 'pharmacy:credentials:read' },
      { key: 'nav.governance', icon: 'pi-shield', routerLink: '/settings/governance', permission: 'pharmacy:break-glass:review' },
    ],
  },
  {
    key: 'navHub.reports',
    icon: 'pi-chart-bar',
    tabs: [
      { key: 'nav.analytics', icon: 'pi-chart-bar', routerLink: '/analytics', permission: 'pharmacy:analytics:read' },
      { key: 'nav.dispenseIssueReconciliation', icon: 'pi-file-check', routerLink: '/reports/dispense-issue-reconciliation', permission: 'pharmacy:dispensing:read' },
      { key: 'nav.reportsHub', icon: 'pi-folder-open', routerLink: '/reports', permission: null },
    ],
  },

  // Its own row and no tabs: a scan-first screen for a handheld, whose own scan field routes a
  // scanned label, manifest key or register location straight to the work it names.
  { key: 'nav.handheld', icon: 'pi-mobile', routerLink: '/handheld', permission: null },
];
