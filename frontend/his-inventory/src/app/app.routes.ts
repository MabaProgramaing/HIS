import { Route } from '@angular/router';
import { authGuard, permissionGuard } from '@greenland/his-shared';

export const appRoutes: Route[] = [
  {
    path: '',
    canActivate: [authGuard, permissionGuard],
    data: { permission: 'module:inventory' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', loadComponent: () => import('./dashboard/dashboard.page').then((m) => m.DashboardPage) },
      { path: 'items', loadComponent: () => import('./items/item-list.page').then((m) => m.ItemListPage) },
      { path: 'items/new', loadComponent: () => import('./items/item-form.page').then((m) => m.ItemFormPage) },
      { path: 'items/:id', loadComponent: () => import('./items/item-form.page').then((m) => m.ItemFormPage) },
      {
        path: 'items/:itemId/movement-analysis',
        loadComponent: () =>
          import('./item-movement-analysis/item-movement-analysis.page').then((m) => m.ItemMovementAnalysisPage),
      },
      {
        path: 'item-master-data',
        loadComponent: () => import('./item-master-data/item-master-data.page').then((m) => m.ItemMasterDataPage),
      },
      {
        path: 'warehouses',
        loadComponent: () => import('./warehouses/warehouse-list.page').then((m) => m.WarehouseListPage),
      },
      { path: 'ledger', loadComponent: () => import('./ledger/ledger.page').then((m) => m.LedgerPage) },
      { path: 'issues', loadComponent: () => import('./issues/issues-list.page').then((m) => m.IssuesListPage) },
      {
        path: 'issues/new',
        loadComponent: () => import('./issues/issue-stock-form.page').then((m) => m.IssueStockFormPage),
      },
      {
        path: 'stock-overview',
        loadComponent: () => import('./stock-overview/stock-overview.page').then((m) => m.StockOverviewPage),
      },
      {
        path: 'warehouse-shortages',
        loadComponent: () =>
          import('./warehouse-shortages/warehouse-shortages.page').then((m) => m.WarehouseShortagesPage),
      },
      {
        path: 'expiring-stock',
        loadComponent: () =>
          import('./expiring-stock/expiring-stock.page').then((m) => m.ExpiringStockPage),
      },
      {
        path: 'stock-valuation',
        loadComponent: () =>
          import('./stock-valuation/stock-valuation.page').then((m) => m.StockValuationPage),
      },
      {
        path: 'goods-receipts',
        loadComponent: () =>
          import('./goods-receipts/goods-receipt-list.page').then((m) => m.GoodsReceiptListPage),
      },
      {
        path: 'goods-receipts/:id',
        loadComponent: () =>
          import('./goods-receipts/goods-receipt-detail.page').then((m) => m.GoodsReceiptDetailPage),
      },
      {
        path: 'quality-inspections',
        loadComponent: () => import('./quality/inspection-worklist.page').then((m) => m.InspectionWorklistPage),
      },
      {
        path: 'quarantine',
        loadComponent: () => import('./quality/quarantine.page').then((m) => m.QuarantinePage),
      },
      {
        path: 'supplier-returns',
        loadComponent: () => import('./quality/supplier-return-list.page').then((m) => m.SupplierReturnListPage),
      },
      {
        path: 'supplier-returns/:id',
        loadComponent: () => import('./quality/supplier-return-detail.page').then((m) => m.SupplierReturnDetailPage),
      },
      {
        path: 'department-requisitions',
        loadComponent: () => import('./distribution/requisition-list.page').then((m) => m.RequisitionListPage),
      },
      {
        path: 'department-requisitions/:id',
        loadComponent: () => import('./distribution/requisition-detail.page').then((m) => m.RequisitionDetailPage),
      },
      {
        path: 'pick-lists',
        loadComponent: () => import('./distribution/pick-list.page').then((m) => m.PickListPage),
      },
      {
        path: 'pick-lists/:id',
        loadComponent: () => import('./distribution/pick-list.page').then((m) => m.PickListPage),
      },
      {
        path: 'consumption-report',
        loadComponent: () =>
          import('./traceability/consumption-report.page').then((m) => m.ConsumptionReportPage),
      },
      {
        path: 'trace',
        loadComponent: () => import('./traceability/trace-explorer.page').then((m) => m.TraceExplorerPage),
      },
      {
        path: 'procedure-templates',
        loadComponent: () => import('./procedures/procedure-template.page').then((m) => m.ProcedureTemplatePage),
      },
      {
        path: 'procedure-templates/:id',
        loadComponent: () =>
          import('./procedures/procedure-template-detail.page').then((m) => m.ProcedureTemplateDetailPage),
      },
      {
        path: 'picking-policies',
        loadComponent: () => import('./distribution/picking-policy.page').then((m) => m.PickingPolicyPage),
      },
      {
        path: 'stock-transfers',
        loadComponent: () => import('./distribution/transfer-list.page').then((m) => m.TransferListPage),
      },
      {
        path: 'stock-transfers/:id',
        loadComponent: () => import('./distribution/transfer-detail.page').then((m) => m.TransferDetailPage),
      },
      {
        path: 'reservations',
        loadComponent: () => import('./reservations/reservation-list.page').then((m) => m.ReservationListPage),
      },
      {
        path: 'invoice-matching',
        loadComponent: () => import('./invoice-matching/invoice-matching.page').then((m) => m.InvoiceMatchingPage),
      },
      {
        path: 'suppliers',
        loadComponent: () => import('./suppliers/supplier-list.page').then((m) => m.SupplierListPage),
      },
      {
        path: 'suppliers/:id/scorecard',
        loadComponent: () => import('./suppliers/supplier-scorecard.page').then((m) => m.SupplierScorecardPage),
      },
      {
        path: 'suppliers/:id/catalog',
        loadComponent: () => import('./suppliers/supplier-catalog.page').then((m) => m.SupplierCatalogPage),
      },
      {
        path: 'purchase-orders',
        loadComponent: () =>
          import('./purchase-orders/purchase-order-list.page').then((m) => m.PurchaseOrderListPage),
      },
      {
        path: 'purchase-orders/new',
        loadComponent: () =>
          import('./purchase-orders/purchase-order-form.page').then((m) => m.PurchaseOrderFormPage),
      },
      {
        path: 'purchase-orders/:id/edit',
        loadComponent: () =>
          import('./purchase-orders/purchase-order-form.page').then((m) => m.PurchaseOrderFormPage),
      },
      {
        path: 'purchase-orders/:id',
        loadComponent: () =>
          import('./purchase-orders/purchase-order-detail.page').then((m) => m.PurchaseOrderDetailPage),
      },
      {
        path: 'warehouse-transfers',
        loadComponent: () =>
          import('./warehouse-transfers/warehouse-transfer-list.page').then((m) => m.WarehouseTransferListPage),
      },
      {
        path: 'warehouse-transfers/new',
        loadComponent: () =>
          import('./warehouse-transfers/warehouse-transfer-form.page').then((m) => m.WarehouseTransferFormPage),
      },
      {
        path: 'warehouse-transfers/:id',
        loadComponent: () =>
          import('./warehouse-transfers/warehouse-transfer-detail.page').then((m) => m.WarehouseTransferDetailPage),
      },
      {
        path: 'cycle-counts',
        loadComponent: () => import('./cycle-counts/cycle-count-list.page').then((m) => m.CycleCountListPage),
      },
      {
        path: 'cycle-counts/new',
        loadComponent: () => import('./cycle-counts/cycle-count-form.page').then((m) => m.CycleCountFormPage),
      },
      {
        path: 'cycle-counts/:id',
        loadComponent: () => import('./cycle-counts/cycle-count-detail.page').then((m) => m.CycleCountDetailPage),
      },
      {
        path: 'audit-log',
        canActivate: [permissionGuard],
        data: { permission: 'audit:log:read' },
        loadComponent: () => import('./audit-log/audit-log.page').then((m) => m.AuditLogPage),
      },
      {
        path: 'integration',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:integration:read' },
        loadComponent: () =>
          import('./integration/integration-diagnostics.page').then((m) => m.IntegrationDiagnosticsPage),
      },
      {
        path: 'manufacturers',
        loadComponent: () => import('./manufacturers/manufacturer-list.page').then((m) => m.ManufacturerListPage),
      },
      {
        path: 'adjustments',
        loadComponent: () => import('./adjustments/adjustment-list.page').then((m) => m.AdjustmentListPage),
      },
      {
        path: 'adjustments/new',
        loadComponent: () => import('./adjustments/adjustment-form.page').then((m) => m.AdjustmentFormPage),
      },
      {
        path: 'adjustments/:id',
        loadComponent: () => import('./adjustments/adjustment-detail.page').then((m) => m.AdjustmentDetailPage),
      },
      {
        path: 'requisitions',
        loadComponent: () => import('./requisitions/requisition-list.page').then((m) => m.RequisitionListPage),
      },
      {
        path: 'requisitions/new',
        loadComponent: () => import('./requisitions/requisition-form.page').then((m) => m.RequisitionFormPage),
      },
      {
        path: 'requisitions/:id',
        loadComponent: () => import('./requisitions/requisition-detail.page').then((m) => m.RequisitionDetailPage),
      },
      {
        path: 'returns',
        loadComponent: () => import('./returns/return-list.page').then((m) => m.ReturnListPage),
      },
      {
        path: 'returns/:id',
        loadComponent: () => import('./returns/return-detail.page').then((m) => m.ReturnDetailPage),
      },
      {
        path: 'disposals',
        loadComponent: () => import('./disposals/disposal-list.page').then((m) => m.DisposalListPage),
      },
      {
        path: 'disposals/:id',
        loadComponent: () => import('./disposals/disposal-detail.page').then((m) => m.DisposalDetailPage),
      },
      {
        path: 'recalls',
        loadComponent: () => import('./recalls/recall-list.page').then((m) => m.RecallListPage),
      },
      {
        path: 'recalls/:id',
        loadComponent: () => import('./recalls/recall-detail.page').then((m) => m.RecallDetailPage),
      },
      {
        path: 'consignment',
        loadComponent: () => import('./consignment/consignment-list.page').then((m) => m.ConsignmentListPage),
      },
      {
        path: 'consignment/:id',
        loadComponent: () => import('./consignment/consignment-detail.page').then((m) => m.ConsignmentDetailPage),
      },
      {
        path: 'replenishment',
        loadComponent: () => import('./replenishment/replenishment.page').then((m) => m.ReplenishmentPage),
      },
      {
        path: 'classification',
        loadComponent: () => import('./classification/classification.page').then((m) => m.ClassificationPage),
      },
      {
        path: 'supplier-contracts',
        loadComponent: () =>
          import('./supplier-contracts/supplier-contract-list.page').then((m) => m.SupplierContractListPage),
      },
      {
        path: 'supplier-contracts/:id',
        loadComponent: () =>
          import('./supplier-contracts/supplier-contract-detail.page').then((m) => m.SupplierContractDetailPage),
      },
      {
        path: 'supplier-scorecards',
        loadComponent: () =>
          import('./supplier-scorecards/scorecard.page').then((m) => m.ScorecardPage),
      },
      {
        path: 'spec-reports',
        loadComponent: () => import('./spec-reports/spec-reports.page').then((m) => m.SpecReportsPage),
      },
      {
        path: 'analytics',
        loadComponent: () => import('./analytics/kpi.page').then((m) => m.KpiPage),
      },
      {
        path: 'barcodes',
        loadComponent: () => import('./barcodes/barcode.page').then((m) => m.BarcodePage),
      },
      {
        path: 'cold-chain',
        loadComponent: () => import('./cold-chain/cold-chain.page').then((m) => m.ColdChainPage),
      },
      {
        path: 'rfqs',
        loadComponent: () => import('./rfqs/rfq-list.page').then((m) => m.RfqListPage),
      },
      {
        path: 'rfqs/new',
        loadComponent: () => import('./rfqs/rfq-form.page').then((m) => m.RfqFormPage),
      },
      {
        path: 'rfqs/:id',
        loadComponent: () => import('./rfqs/rfq-detail.page').then((m) => m.RfqDetailPage),
      },
    ],
  },
];
