import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:inventory' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'hospital-map',
        canActivate: [permissionGuard],
        data: { permission: 'facility:map:read' },
        loadComponent: () => import('./hospital-map/hospital-map.page').then((m) => m.HospitalMapPage),
      },
      {
        path: 'dashboard',
        loadChildren: () =>
          import('./routes/dashboard.routes').then((m) => m.DASHBOARD_ROUTES),
      },
      {
        path: 'items',
        loadChildren: () =>
          import('./routes/items.routes').then((m) => m.ITEMS_ROUTES),
      },
      {
        path: 'item-master-data',
        loadChildren: () =>
          import('./routes/item-master-data.routes').then(
            (m) => m.ITEM_MASTER_DATA_ROUTES,
          ),
      },
      {
        path: 'warehouses',
        loadChildren: () =>
          import('./routes/warehouses.routes').then((m) => m.WAREHOUSES_ROUTES),
      },
      {
        path: 'ledger',
        loadChildren: () =>
          import('./routes/ledger.routes').then((m) => m.LEDGER_ROUTES),
      },
      {
        path: 'issues',
        loadChildren: () =>
          import('./routes/issues.routes').then((m) => m.ISSUES_ROUTES),
      },
      {
        path: 'stock-overview',
        loadChildren: () =>
          import('./routes/stock-overview.routes').then(
            (m) => m.STOCK_OVERVIEW_ROUTES,
          ),
      },
      {
        path: 'warehouse-shortages',
        loadChildren: () =>
          import('./routes/warehouse-shortages.routes').then(
            (m) => m.WAREHOUSE_SHORTAGES_ROUTES,
          ),
      },
      {
        path: 'expiring-stock',
        loadChildren: () =>
          import('./routes/expiring-stock.routes').then(
            (m) => m.EXPIRING_STOCK_ROUTES,
          ),
      },
      {
        path: 'stock-valuation',
        loadChildren: () =>
          import('./routes/stock-valuation.routes').then(
            (m) => m.STOCK_VALUATION_ROUTES,
          ),
      },
      {
        path: 'goods-receipts',
        loadChildren: () =>
          import('./routes/goods-receipts.routes').then(
            (m) => m.GOODS_RECEIPTS_ROUTES,
          ),
      },
      {
        path: 'quality-inspections',
        loadChildren: () =>
          import('./routes/quality-inspections.routes').then(
            (m) => m.QUALITY_INSPECTIONS_ROUTES,
          ),
      },
      {
        path: 'quarantine',
        loadChildren: () =>
          import('./routes/quarantine.routes').then((m) => m.QUARANTINE_ROUTES),
      },
      {
        path: 'supplier-returns',
        loadChildren: () =>
          import('./routes/supplier-returns.routes').then(
            (m) => m.SUPPLIER_RETURNS_ROUTES,
          ),
      },
      {
        path: 'department-requisitions',
        loadChildren: () =>
          import('./routes/department-requisitions.routes').then(
            (m) => m.DEPARTMENT_REQUISITIONS_ROUTES,
          ),
      },
      {
        path: 'pick-lists',
        loadChildren: () =>
          import('./routes/pick-lists.routes').then((m) => m.PICK_LISTS_ROUTES),
      },
      {
        path: 'consumption-report',
        loadChildren: () =>
          import('./routes/consumption-report.routes').then(
            (m) => m.CONSUMPTION_REPORT_ROUTES,
          ),
      },
      {
        path: 'trace',
        loadChildren: () =>
          import('./routes/trace.routes').then((m) => m.TRACE_ROUTES),
      },
      {
        path: 'procedure-templates',
        loadChildren: () =>
          import('./routes/procedure-templates.routes').then(
            (m) => m.PROCEDURE_TEMPLATES_ROUTES,
          ),
      },
      {
        path: 'picking-policies',
        loadChildren: () =>
          import('./routes/picking-policies.routes').then(
            (m) => m.PICKING_POLICIES_ROUTES,
          ),
      },
      {
        path: 'stock-transfers',
        loadChildren: () =>
          import('./routes/stock-transfers.routes').then(
            (m) => m.STOCK_TRANSFERS_ROUTES,
          ),
      },
      {
        path: 'reservations',
        loadChildren: () =>
          import('./routes/reservations.routes').then(
            (m) => m.RESERVATIONS_ROUTES,
          ),
      },
      {
        path: 'invoice-matching',
        loadChildren: () =>
          import('./routes/invoice-matching.routes').then(
            (m) => m.INVOICE_MATCHING_ROUTES,
          ),
      },
      {
        path: 'suppliers',
        loadChildren: () =>
          import('./routes/suppliers.routes').then((m) => m.SUPPLIERS_ROUTES),
      },
      {
        path: 'purchase-orders',
        loadChildren: () =>
          import('./routes/purchase-orders.routes').then(
            (m) => m.PURCHASE_ORDERS_ROUTES,
          ),
      },
      {
        path: 'warehouse-transfers',
        loadChildren: () =>
          import('./routes/warehouse-transfers.routes').then(
            (m) => m.WAREHOUSE_TRANSFERS_ROUTES,
          ),
      },
      {
        path: 'cycle-counts',
        loadChildren: () =>
          import('./routes/cycle-counts.routes').then(
            (m) => m.CYCLE_COUNTS_ROUTES,
          ),
      },
      {
        path: 'audit-log',
        loadChildren: () =>
          import('./routes/audit-log.routes').then((m) => m.AUDIT_LOG_ROUTES),
      },
      {
        path: 'integration',
        loadChildren: () =>
          import('./routes/integration.routes').then(
            (m) => m.INTEGRATION_ROUTES,
          ),
      },
      {
        path: 'manufacturers',
        loadChildren: () =>
          import('./routes/manufacturers.routes').then(
            (m) => m.MANUFACTURERS_ROUTES,
          ),
      },
      {
        path: 'procurement/wizard',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:rfqs:write' },
        loadComponent: () => import('./procurement/procurement-wizard.page').then((m) => m.ProcurementWizardPage),
      },
      {
        path: 'reports',
        loadComponent: () => import('./reports/reports-hub.page').then((m) => m.ReportsHubPage),
      },
      {
        path: 'notification-settings',
        loadComponent: () =>
          import('./notification-settings/notification-settings.page').then((m) => m.NotificationSettingsPage),
      },
      {
        path: 'alert-rules',
        loadChildren: () =>
          import('./routes/alert-rules.routes').then(
            (m) => m.ALERT_RULES_ROUTES,
          ),
      },
      {
        path: 'adjustments',
        loadChildren: () =>
          import('./routes/adjustments.routes').then(
            (m) => m.ADJUSTMENTS_ROUTES,
          ),
      },
      {
        path: 'requisitions',
        loadChildren: () =>
          import('./routes/requisitions.routes').then(
            (m) => m.REQUISITIONS_ROUTES,
          ),
      },
      {
        path: 'returns',
        loadChildren: () =>
          import('./routes/returns.routes').then((m) => m.RETURNS_ROUTES),
      },
      {
        path: 'asns',
        loadChildren: () =>
          import('./routes/asns.routes').then((m) => m.ASNS_ROUTES),
      },
      {
        path: 'disposals',
        loadChildren: () =>
          import('./routes/disposals.routes').then((m) => m.DISPOSALS_ROUTES),
      },
      {
        path: 'recalls',
        loadChildren: () =>
          import('./routes/recalls.routes').then((m) => m.RECALLS_ROUTES),
      },
      {
        path: 'consignment',
        loadChildren: () =>
          import('./routes/consignment.routes').then(
            (m) => m.CONSIGNMENT_ROUTES,
          ),
      },
      {
        path: 'replenishment',
        loadChildren: () =>
          import('./routes/replenishment.routes').then(
            (m) => m.REPLENISHMENT_ROUTES,
          ),
      },
      {
        path: 'classification',
        loadChildren: () =>
          import('./routes/classification.routes').then(
            (m) => m.CLASSIFICATION_ROUTES,
          ),
      },
      {
        path: 'supplier-contracts',
        loadChildren: () =>
          import('./routes/supplier-contracts.routes').then(
            (m) => m.SUPPLIER_CONTRACTS_ROUTES,
          ),
      },
      {
        path: 'supplier-scorecards',
        loadChildren: () =>
          import('./routes/supplier-scorecards.routes').then(
            (m) => m.SUPPLIER_SCORECARDS_ROUTES,
          ),
      },
      {
        path: 'spec-reports',
        loadChildren: () =>
          import('./routes/spec-reports.routes').then(
            (m) => m.SPEC_REPORTS_ROUTES,
          ),
      },
      {
        path: 'analytics',
        loadChildren: () =>
          import('./routes/analytics.routes').then((m) => m.ANALYTICS_ROUTES),
      },
      {
        path: 'barcodes',
        loadChildren: () =>
          import('./routes/barcodes.routes').then((m) => m.BARCODES_ROUTES),
      },
      {
        path: 'rfid',
        loadChildren: () =>
          import('./routes/rfid.routes').then((m) => m.RFID_ROUTES),
      },
      {
        path: 'cold-chain',
        loadChildren: () =>
          import('./routes/cold-chain.routes').then((m) => m.COLD_CHAIN_ROUTES),
      },
      {
        path: 'rfqs',
        loadChildren: () =>
          import('./routes/rfqs.routes').then((m) => m.RFQS_ROUTES),
      },
      {
        // Last, and inside the module frame: a wrong URL should still show the nav it was typed
        // into, rather than a blank page that reads as a screen which failed to load.
        path: '**',
        loadComponent: () =>
          import('./shared/not-found.page').then((m) => m.NotFoundPage),
      },
    ],
  },
];
