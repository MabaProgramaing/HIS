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
        path: 'dashboard',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:dashboard:read' },
        loadComponent: () => import('./dashboard/dashboard.page').then((m) => m.DashboardPage),
      },
      {
        path: 'items',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:items:read' },
        loadComponent: () => import('./items/item-list.page').then((m) => m.ItemListPage),
      },
      {
        path: 'items/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:items:read' },
        loadComponent: () => import('./items/item-form.page').then((m) => m.ItemFormPage),
      },
      {
        path: 'items/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:items:read' },
        loadComponent: () => import('./items/item-form.page').then((m) => m.ItemFormPage),
      },
      {
        path: 'items/:itemId/movement-analysis',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:items:read' },
        loadComponent: () =>
          import('./item-movement-analysis/item-movement-analysis.page').then((m) => m.ItemMovementAnalysisPage),
      },
      {
        path: 'item-master-data',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:item-categories:read' },
        loadComponent: () => import('./item-master-data/item-master-data.page').then((m) => m.ItemMasterDataPage),
      },
      {
        path: 'warehouses',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:warehouses:read' },
        loadComponent: () => import('./warehouses/warehouse-list.page').then((m) => m.WarehouseListPage),
      },
      {
        path: 'ledger',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:ledger:read' },
        loadComponent: () => import('./ledger/ledger.page').then((m) => m.LedgerPage),
      },
      {
        path: 'issues',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:issues:read' },
        loadComponent: () => import('./issues/issues-list.page').then((m) => m.IssuesListPage),
      },
      {
        path: 'issues/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:issues:read' },
        loadComponent: () => import('./issues/issue-stock-form.page').then((m) => m.IssueStockFormPage),
      },
      {
        path: 'stock-overview',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:reports:read' },
        loadComponent: () => import('./stock-overview/stock-overview.page').then((m) => m.StockOverviewPage),
      },
      {
        path: 'warehouse-shortages',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:reports:read' },
        loadComponent: () =>
          import('./warehouse-shortages/warehouse-shortages.page').then((m) => m.WarehouseShortagesPage),
      },
      {
        path: 'expiring-stock',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:reports:read' },
        loadComponent: () =>
          import('./expiring-stock/expiring-stock.page').then((m) => m.ExpiringStockPage),
      },
      {
        path: 'stock-valuation',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:cost:view' },
        loadComponent: () =>
          import('./stock-valuation/stock-valuation.page').then((m) => m.StockValuationPage),
      },
      {
        path: 'goods-receipts',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:goods-receipts:read' },
        loadComponent: () =>
          import('./goods-receipts/goods-receipt-list.page').then((m) => m.GoodsReceiptListPage),
      },
      {
        path: 'goods-receipts/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:goods-receipts:read' },
        loadComponent: () =>
          import('./goods-receipts/goods-receipt-detail.page').then((m) => m.GoodsReceiptDetailPage),
      },
      {
        path: 'quality-inspections',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:inspect:read' },
        loadComponent: () => import('./quality/inspection-worklist.page').then((m) => m.InspectionWorklistPage),
      },
      {
        path: 'quality-inspections/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:inspect:read' },
        loadComponent: () => import('./quality/inspection-detail.page').then((m) => m.InspectionDetailPage),
      },
      {
        path: 'quarantine',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:inspect:read' },
        loadComponent: () => import('./quality/quarantine.page').then((m) => m.QuarantinePage),
      },
      {
        path: 'supplier-returns',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:supplier-returns:read' },
        loadComponent: () => import('./quality/supplier-return-list.page').then((m) => m.SupplierReturnListPage),
      },
      {
        path: 'supplier-returns/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:supplier-returns:read' },
        loadComponent: () => import('./quality/supplier-return-detail.page').then((m) => m.SupplierReturnDetailPage),
      },
      {
        path: 'department-requisitions',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:department-requisitions:read' },
        loadComponent: () => import('./distribution/requisition-list.page').then((m) => m.RequisitionListPage),
      },
      {
        path: 'department-requisitions/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:department-requisitions:read' },
        loadComponent: () => import('./distribution/requisition-detail.page').then((m) => m.RequisitionDetailPage),
      },
      {
        path: 'pick-lists',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:picking:read' },
        loadComponent: () => import('./distribution/pick-list.page').then((m) => m.PickListPage),
      },
      {
        path: 'pick-lists/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:picking:read' },
        loadComponent: () => import('./distribution/pick-list.page').then((m) => m.PickListPage),
      },
      {
        path: 'consumption-report',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:patient-consumption:read' },
        loadComponent: () =>
          import('./traceability/consumption-report.page').then((m) => m.ConsumptionReportPage),
      },
      {
        path: 'trace',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:stock-lots:read' },
        loadComponent: () => import('./traceability/trace-explorer.page').then((m) => m.TraceExplorerPage),
      },
      {
        path: 'procedure-templates',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:procedure-templates:read' },
        loadComponent: () => import('./procedures/procedure-template.page').then((m) => m.ProcedureTemplatePage),
      },
      {
        path: 'procedure-templates/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:procedure-templates:read' },
        loadComponent: () =>
          import('./procedures/procedure-template-detail.page').then((m) => m.ProcedureTemplateDetailPage),
      },
      {
        path: 'picking-policies',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:picking-policies:read' },
        loadComponent: () => import('./distribution/picking-policy.page').then((m) => m.PickingPolicyPage),
      },
      {
        path: 'stock-transfers',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:transfers:read' },
        loadComponent: () => import('./distribution/transfer-list.page').then((m) => m.TransferListPage),
      },
      {
        path: 'stock-transfers/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:transfers:read' },
        loadComponent: () => import('./distribution/transfer-detail.page').then((m) => m.TransferDetailPage),
      },
      {
        path: 'reservations',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:reservations:read' },
        loadComponent: () => import('./reservations/reservation-list.page').then((m) => m.ReservationListPage),
      },
      {
        path: 'invoice-matching',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:invoice-matching:read' },
        loadComponent: () => import('./invoice-matching/invoice-matching.page').then((m) => m.InvoiceMatchingPage),
      },
      {
        path: 'suppliers',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:suppliers:read' },
        loadComponent: () => import('./suppliers/supplier-list.page').then((m) => m.SupplierListPage),
      },
      {
        path: 'suppliers/:id/scorecard',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:suppliers:read' },
        loadComponent: () => import('./suppliers/supplier-scorecard.page').then((m) => m.SupplierScorecardPage),
      },
      {
        path: 'suppliers/:id/catalog',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:suppliers:read' },
        loadComponent: () => import('./suppliers/supplier-catalog.page').then((m) => m.SupplierCatalogPage),
      },
      {
        path: 'purchase-orders',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:purchase-orders:read' },
        loadComponent: () =>
          import('./purchase-orders/purchase-order-list.page').then((m) => m.PurchaseOrderListPage),
      },
      {
        path: 'purchase-orders/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:purchase-orders:read' },
        loadComponent: () =>
          import('./purchase-orders/purchase-order-form.page').then((m) => m.PurchaseOrderFormPage),
      },
      {
        path: 'purchase-orders/:id/edit',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:purchase-orders:read' },
        loadComponent: () =>
          import('./purchase-orders/purchase-order-form.page').then((m) => m.PurchaseOrderFormPage),
      },
      {
        path: 'purchase-orders/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:purchase-orders:read' },
        loadComponent: () =>
          import('./purchase-orders/purchase-order-detail.page').then((m) => m.PurchaseOrderDetailPage),
      },
      {
        path: 'warehouse-transfers',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:transfers:read' },
        loadComponent: () =>
          import('./warehouse-transfers/warehouse-transfer-list.page').then((m) => m.WarehouseTransferListPage),
      },
      {
        path: 'warehouse-transfers/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:transfers:read' },
        loadComponent: () =>
          import('./warehouse-transfers/warehouse-transfer-form.page').then((m) => m.WarehouseTransferFormPage),
      },
      {
        path: 'warehouse-transfers/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:transfers:read' },
        loadComponent: () =>
          import('./warehouse-transfers/warehouse-transfer-detail.page').then((m) => m.WarehouseTransferDetailPage),
      },
      {
        path: 'cycle-counts',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:cycle-counts:read' },
        loadComponent: () => import('./cycle-counts/cycle-count-list.page').then((m) => m.CycleCountListPage),
      },
      {
        path: 'cycle-counts/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:cycle-counts:read' },
        loadComponent: () => import('./cycle-counts/cycle-count-form.page').then((m) => m.CycleCountFormPage),
      },
      {
        path: 'cycle-counts/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:cycle-counts:read' },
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
        canActivate: [permissionGuard],
        data: { permission: 'inventory:manufacturers:read' },
        loadComponent: () => import('./manufacturers/manufacturer-list.page').then((m) => m.ManufacturerListPage),
      },
      {
        path: 'adjustments',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:adjustments:read' },
        loadComponent: () => import('./adjustments/adjustment-list.page').then((m) => m.AdjustmentListPage),
      },
      {
        path: 'adjustments/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:adjustments:read' },
        loadComponent: () => import('./adjustments/adjustment-form.page').then((m) => m.AdjustmentFormPage),
      },
      {
        path: 'adjustments/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:adjustments:read' },
        loadComponent: () => import('./adjustments/adjustment-detail.page').then((m) => m.AdjustmentDetailPage),
      },
      {
        path: 'requisitions',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:requisitions:read' },
        loadComponent: () => import('./requisitions/requisition-list.page').then((m) => m.RequisitionListPage),
      },
      {
        path: 'requisitions/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:requisitions:read' },
        loadComponent: () => import('./requisitions/requisition-form.page').then((m) => m.RequisitionFormPage),
      },
      {
        path: 'requisitions/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:requisitions:read' },
        loadComponent: () => import('./requisitions/requisition-detail.page').then((m) => m.RequisitionDetailPage),
      },
      {
        path: 'returns',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:returns:read' },
        loadComponent: () => import('./returns/return-list.page').then((m) => m.ReturnListPage),
      },
      {
        path: 'returns/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:returns:read' },
        loadComponent: () => import('./returns/return-detail.page').then((m) => m.ReturnDetailPage),
      },
      {
        path: 'asns',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:asn:read' },
        loadComponent: () => import('./asns/asn-list.page').then((m) => m.AsnListPage),
      },
      {
        path: 'asns/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:asn:read' },
        loadComponent: () => import('./asns/asn-detail.page').then((m) => m.AsnDetailPage),
      },
      {
        path: 'disposals',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:disposals:read' },
        loadComponent: () => import('./disposals/disposal-list.page').then((m) => m.DisposalListPage),
      },
      {
        path: 'disposals/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:disposals:read' },
        loadComponent: () => import('./disposals/disposal-detail.page').then((m) => m.DisposalDetailPage),
      },
      {
        path: 'recalls',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:recalls:read' },
        loadComponent: () => import('./recalls/recall-list.page').then((m) => m.RecallListPage),
      },
      {
        path: 'recalls/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:recalls:read' },
        loadComponent: () => import('./recalls/recall-detail.page').then((m) => m.RecallDetailPage),
      },
      {
        path: 'consignment',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:consignment:read' },
        loadComponent: () => import('./consignment/consignment-list.page').then((m) => m.ConsignmentListPage),
      },
      {
        path: 'consignment/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:consignment:read' },
        loadComponent: () => import('./consignment/consignment-detail.page').then((m) => m.ConsignmentDetailPage),
      },
      {
        path: 'replenishment',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:parlevels:read' },
        loadComponent: () => import('./replenishment/replenishment.page').then((m) => m.ReplenishmentPage),
      },
      {
        path: 'classification',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:classification:read' },
        loadComponent: () => import('./classification/classification.page').then((m) => m.ClassificationPage),
      },
      {
        path: 'supplier-contracts',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:contracts:read' },
        loadComponent: () =>
          import('./supplier-contracts/supplier-contract-list.page').then((m) => m.SupplierContractListPage),
      },
      {
        path: 'supplier-contracts/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:contracts:read' },
        loadComponent: () =>
          import('./supplier-contracts/supplier-contract-detail.page').then((m) => m.SupplierContractDetailPage),
      },
      {
        path: 'supplier-scorecards',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:suppliers:scorecard' },
        loadComponent: () =>
          import('./supplier-scorecards/scorecard.page').then((m) => m.ScorecardPage),
      },
      {
        path: 'spec-reports',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:reports:read' },
        loadComponent: () => import('./spec-reports/spec-reports.page').then((m) => m.SpecReportsPage),
      },
      {
        path: 'analytics',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:analytics:read' },
        loadComponent: () => import('./analytics/kpi.page').then((m) => m.KpiPage),
      },
      {
        path: 'barcodes',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:barcodes:read' },
        loadComponent: () => import('./barcodes/barcode.page').then((m) => m.BarcodePage),
      },
      {
        path: 'rfid',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:rfid:read' },
        loadComponent: () => import('./rfid/rfid.page').then((m) => m.RfidPage),
      },
      {
        path: 'cold-chain',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:coldchain:read' },
        loadComponent: () => import('./cold-chain/cold-chain.page').then((m) => m.ColdChainPage),
      },
      {
        path: 'rfqs',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:rfqs:read' },
        loadComponent: () => import('./rfqs/rfq-list.page').then((m) => m.RfqListPage),
      },
      {
        path: 'rfqs/new',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:rfqs:read' },
        loadComponent: () => import('./rfqs/rfq-form.page').then((m) => m.RfqFormPage),
      },
      {
        path: 'rfqs/:id',
        canActivate: [permissionGuard],
        data: { permission: 'inventory:rfqs:read' },
        loadComponent: () => import('./rfqs/rfq-detail.page').then((m) => m.RfqDetailPage),
      },
      {
        // Last, and inside the module frame: a wrong URL should still show the nav it was typed
        // into, rather than a blank page that reads as a screen which failed to load.
        path: '**',
        loadComponent: () => import('./shared/not-found.page').then((m) => m.NotFoundPage),
      },
    ],
  },
];
