# Inventory audit coverage

*2026-09-12 (HIS-045).* Every inventory command writes one `AuditLog` row through `AuditLoggingBehavior` once it
succeeds — who, when, the command name as the action code, the entity and its id, and a summary. Before this,
63 of 189 did not (the whole procurement lifecycle, the adjustment chain, cycle-count start/record/cancel,
every master-data edit). `InventoryAuditCoverageTests.EveryInventoryCommand_IsAudited_UnlessSystemDispatched`
keeps it that way; the three exemptions below are the whole allow-list.

A command states its own summary (`IAuditableAction.Summary`); the three that need the outcome implement
`IAuditSummaryProvider` and are read after the handler ran: **approving a purchase order** (net total, currency,
supplier, line count), **posting an adjustment** (lines, net quantity, value impact), **awarding quotation lines**
(lines awarded now, lines awarded in total and their value).

## Exempt

| Command | Why |
|---|---|
| `SweepStockExpiryCommand` | system-dispatched (scheduler, no caller); effects reach the ledger through domain events |
| `ExpireStaleReservationsCommand` | system-dispatched; the on-demand sweep (RequestReservationExpirySweepCommand) is audited |
| `IngestRfidReadsCommand` | device traffic: a reader batch every few seconds; a read is an observation, never a movement |

## Audited (185)

| Feature | Command | Entity | Summary |
|---|---|---|---|
| Alerting | `CreateAlertRuleCommand` | InventoryAlertRule | _generic_ |
| Alerting | `DeleteAlertRuleCommand` | InventoryAlertRule | _generic_ |
| Alerting | `SetAlertRuleActiveCommand` | InventoryAlertRule | _generic_ |
| Asns | `AddAsnLineCommand` | AdvanceShippingNotice | _generic_ |
| Asns | `AnnounceAsnCommand` | AdvanceShippingNotice | _generic_ |
| Asns | `CancelAsnCommand` | AdvanceShippingNotice | _generic_ |
| Asns | `CreateAsnCommand` | AdvanceShippingNotice | _generic_ |
| Asns | `CreateGoodsReceiptFromAsnCommand` | AdvanceShippingNotice | _generic_ |
| Asns | `RemoveAsnLineCommand` | AdvanceShippingNotice | _generic_ |
| Barcodes | `AddItemBarcodeCommand` | ItemBarcode | _generic_ |
| Barcodes | `CreateLabelTemplateCommand` | LabelTemplate | _generic_ |
| Barcodes | `DeactivateItemBarcodeCommand` | ItemBarcode | _generic_ |
| Barcodes | `SetDefaultLabelTemplateCommand` | LabelTemplate | _generic_ |
| Classification | `RunAbcAnalysisCommand` | ItemClassification | _generic_ |
| Classification | `SetItemVedCommand` | ItemClassification | _generic_ |
| ColdChain | `RecordTemperatureReadingCommand` | TemperatureReading | _generic_ |
| ColdChain | `ReviewTemperatureExcursionCommand` | TemperatureExcursion | _generic_ |
| Consignment | `ActivateConsignmentAgreementCommand` | ConsignmentAgreement | _generic_ |
| Consignment | `AddConsignmentLineCommand` | ConsignmentAgreement | _generic_ |
| Consignment | `CreateConsignmentAgreementCommand` | ConsignmentAgreement | _generic_ |
| Consignment | `DisputeConsignmentConsumptionCommand` | ConsignmentConsumption | _generic_ |
| Consignment | `InvoiceConsignmentConsumptionCommand` | ConsignmentConsumption | _generic_ |
| Consignment | `MarkLotConsignedCommand` | StockLot | _generic_ |
| Consignment | `RecordConsignmentConsumptionCommand` | ConsignmentConsumption | _generic_ |
| Consignment | `RemoveConsignmentLineCommand` | ConsignmentAgreement | _generic_ |
| Consignment | `SettleConsignmentConsumptionCommand` | ConsignmentConsumption | _generic_ |
| Consignment | `SuspendConsignmentAgreementCommand` | ConsignmentAgreement | _generic_ |
| Consignment | `TerminateConsignmentAgreementCommand` | ConsignmentAgreement | _generic_ |
| CycleCounts | `CancelCycleCountCommand` | CycleCount | Cycle count {Id} cancelled |
| CycleCounts | `CompleteCycleCountCommand` | CycleCount | _generic_ |
| CycleCounts | `CreateCycleCountCommand` | CycleCount | _generic_ |
| CycleCounts | `RecordCycleCountLinesCommand` | CycleCount | {Lines.Count} line(s) recorded on cycle count {Id} |
| CycleCounts | `SeedCycleCountFromRfidReadsCommand` | CycleCount | _generic_ |
| CycleCounts | `StartCycleCountCommand` | CycleCount | Cycle count {Id} started |
| DepartmentRequisitions | `ApproveDepartmentRequisitionCommand` | DepartmentRequisition | _generic_ |
| DepartmentRequisitions | `CancelDepartmentRequisitionCommand` | DepartmentRequisition | _generic_ |
| DepartmentRequisitions | `CloseDepartmentRequisitionCommand` | DepartmentRequisition | _generic_ |
| DepartmentRequisitions | `CreateDepartmentRequisitionCommand` | DepartmentRequisition | _generic_ |
| DepartmentRequisitions | `RecordUnfulfilledQuantityCommand` | DepartmentRequisition | _generic_ |
| DepartmentRequisitions | `SubmitDepartmentRequisitionCommand` | DepartmentRequisition | _generic_ |
| Disposals | `ApproveDisposalRequestCommand` | DisposalRequest | _generic_ |
| Disposals | `CancelDisposalRequestCommand` | DisposalRequest | _generic_ |
| Disposals | `CreateDisposalRequestCommand` | DisposalRequest | _generic_ |
| Disposals | `RecordDisposalCommand` | DisposalRequest | _generic_ |
| Disposals | `RejectDisposalRequestCommand` | DisposalRequest | _generic_ |
| Disposals | `SubmitDisposalRequestCommand` | DisposalRequest | _generic_ |
| GoodsReceipts | `CreateGoodsReceiptCommand` | GoodsReceipt | _generic_ |
| GoodsReceipts | `ResolveReceiptDiscrepancyCommand` | ReceiptDiscrepancy | _generic_ |
| GoodsReceipts | `VoidGoodsReceiptCommand` | GoodsReceipt | _generic_ |
| InventoryAdjustments | `AuthorizeInventoryAdjustmentCommand` | InventoryAdjustment | Inventory adjustment {Id} authorized |
| InventoryAdjustments | `CancelInventoryAdjustmentCommand` | InventoryAdjustment | Inventory adjustment {Id} cancelled |
| InventoryAdjustments | `CreateInventoryAdjustmentCommand` | InventoryAdjustment | Inventory adjustment created for warehouse {WarehouseId} |
| InventoryAdjustments | `PostInventoryAdjustmentCommand` † | InventoryAdjustment | Inventory adjustment {Id} posted |
| InventoryAdjustments | `ProposeInventoryAdjustmentCommand` | InventoryAdjustment | Inventory adjustment {Id} proposed |
| ItemCategories | `CreateItemCategoryCommand` | ItemCategory | Item category {Code} created |
| ItemCategories | `SetItemCategoryActiveCommand` | ItemCategory | Item category {Id} {(IsActive ? activated : deactivated)} |
| ItemCategories | `UpdateItemCategoryCommand` | ItemCategory | Item category {Id} updated |
| Items | `AddItemTagCommand` | Item | Tag {TagId} added to item {ItemId} |
| Items | `CreateItemCommand` | Item | Item {Code} created |
| Items | `RemoveItemTagCommand` | Item | Tag {TagId} removed from item {ItemId} |
| Items | `SetItemActiveCommand` | Item | Item {Id} {(IsActive ? activated : deactivated)} |
| Items | `UpdateItemCommand` | Item | Item {Id} updated |
| ItemTags | `CreateItemTagCommand` | ItemTag | Item tag {Name} created |
| ItemTags | `SetItemTagActiveCommand` | ItemTag | Item tag {Id} {(IsActive ? activated : deactivated)} |
| ItemTags | `UpdateItemTagCommand` | ItemTag | Item tag {Id} updated |
| ItemUnitConversions | `CreateItemUnitConversionCommand` | ItemUnitConversion | Unit conversion created for item {ItemId} |
| ItemUnitConversions | `DeactivateItemUnitConversionCommand` | ItemUnitConversion | Unit conversion {Id} deactivated |
| Ledger | `CorrectTransactionReferenceCommand` | InventoryTransaction | _generic_ |
| Ledger | `PostInventoryTransactionCommand` | InventoryTransaction | _generic_ |
| Ledger | `RebuildStockBalanceCommand` | StockBalance | Stock balances rebuilt from the ledger (item {ItemId?.ToString() ?? all}, warehouse {WarehouseId?.ToString() ?? all}) |
| Ledger | `ReverseInventoryTransactionCommand` | InventoryTransaction | _generic_ |
| Manufacturers | `CreateManufacturerCommand` | Manufacturer | Manufacturer {Code} created |
| Manufacturers | `SetManufacturerActiveCommand` | Manufacturer | Manufacturer {Id} {(IsActive ? activated : deactivated)} |
| Manufacturers | `UpdateManufacturerCommand` | Manufacturer | Manufacturer {Id} updated |
| PatientConsumption | `RecordClinicalConsumptionCommand` | PatientConsumption | _generic_ |
| PatientConsumption | `RecordPatientConsumptionCommand` | PatientConsumption | _generic_ |
| PatientConsumption | `RecordPharmacyDispenseConsumptionCommand` | PatientConsumption | _generic_ |
| PatientConsumption | `ReversePatientConsumptionCommand` | PatientConsumption | _generic_ |
| Picking | `CompletePickAndIssueCommand` | PickList | _generic_ |
| Picking | `ConfirmPickCommand` | PickLine | _generic_ |
| Picking | `ConfirmRequisitionReceiptCommand` | DepartmentRequisition | _generic_ |
| Picking | `CreatePickingStrategyPolicyCommand` | PickingStrategyPolicy | _generic_ |
| Picking | `DeactivatePickingStrategyPolicyCommand` | PickingStrategyPolicy | _generic_ |
| Picking | `GeneratePickListCommand` | PickList | _generic_ |
| Picking | `MarkPickLineUnavailableCommand` | PickLine | _generic_ |
| Picking | `UpdatePickingStrategyPolicyCommand` | PickingStrategyPolicy | _generic_ |
| ProcedureTemplates | `AddKitComponentCommand` | KitComponent | _generic_ |
| ProcedureTemplates | `AddProcedureBomLineCommand` | ProcedureBomLine | _generic_ |
| ProcedureTemplates | `AddProcedureTemplateVersionCommand` | ProcedureTemplateVersion | _generic_ |
| ProcedureTemplates | `CreateLogicalKitCommand` | LogicalKit | _generic_ |
| ProcedureTemplates | `CreateProcedureTemplateCommand` | ProcedureTemplate | _generic_ |
| ProcedureTemplates | `PublishProcedureTemplateVersionCommand` | ProcedureTemplateVersion | _generic_ |
| ProcedureTemplates | `RemoveKitComponentCommand` | KitComponent | _generic_ |
| ProcedureTemplates | `RemoveProcedureBomLineCommand` | ProcedureBomLine | _generic_ |
| ProcedureTemplates | `ReserveProcedureMaterialsCommand` | StockReservation | _generic_ |
| PurchaseOrders | `AddPurchaseOrderDeliveryScheduleCommand` | PurchaseOrder | Delivery schedule added to purchase order {Id} |
| PurchaseOrders | `AddPurchaseOrderLineCommand` | PurchaseOrder | _generic_ |
| PurchaseOrders | `AmendPurchaseOrderCommand` | PurchaseOrder | Purchase order {Id} amended |
| PurchaseOrders | `ApprovePurchaseOrderCommand` † | PurchaseOrder | Purchase order {Id} approved |
| PurchaseOrders | `CancelPurchaseOrderCommand` | PurchaseOrder | Purchase order {Id} cancelled |
| PurchaseOrders | `ClosePurchaseOrderCommand` | PurchaseOrder | Purchase order {Id} closed |
| PurchaseOrders | `CreatePurchaseOrderCommand` | PurchaseOrder | Purchase order created for supplier {SupplierId}, warehouse {WarehouseId}, {Lines.Count} line(s) |
| PurchaseOrders | `RecordSupplierConfirmationCommand` | PurchaseOrder | Supplier confirmation recorded on purchase order {PurchaseOrderId} |
| PurchaseOrders | `RemovePurchaseOrderLineCommand` | PurchaseOrder | _generic_ |
| PurchaseOrders | `SendPurchaseOrderCommand` | PurchaseOrder | Purchase order {Id} sent to the supplier |
| PurchaseOrders | `SetPurchaseOrderTermsCommand` | PurchaseOrder | Terms set on purchase order {Id} |
| PurchaseOrders | `SubmitPurchaseOrderCommand` | PurchaseOrder | Purchase order {Id} submitted for approval |
| PurchaseOrders | `UpdatePurchaseOrderCommand` | PurchaseOrder | _generic_ |
| PurchaseOrders | `UpdatePurchaseOrderLineCommand` | PurchaseOrder | _generic_ |
| PurchaseRequisitions | `CancelPurchaseRequisitionCommand` | PurchaseRequisition | Purchase requisition {Id} cancelled |
| PurchaseRequisitions | `CancelPurchaseRequisitionLineCommand` | PurchaseRequisition | Line {LineId} cancelled on purchase requisition {Id} |
| PurchaseRequisitions | `CreatePurchaseRequisitionCommand` | PurchaseRequisition | Purchase requisition created for facility {FacilityId} |
| PurchaseRequisitions | `RecordPurchaseRequisitionApprovalOutcomeCommand` | PurchaseRequisition | Approval outcome recorded on purchase requisition {Id} |
| PurchaseRequisitions | `ReducePurchaseRequisitionLineCommand` | PurchaseRequisition | Line {LineId} reduced on purchase requisition {Id} |
| PurchaseRequisitions | `SubmitPurchaseRequisitionCommand` | PurchaseRequisition | Purchase requisition {Id} submitted |
| PurchaseRequisitions | `UpdatePurchaseRequisitionDraftCommand` | PurchaseRequisition | Purchase requisition {Id} draft updated |
| QualityInspections | `RecordQualityInspectionCommand` | QualityInspection | _generic_ |
| QualityInspections | `SetRejectedDispositionCommand` | QualityInspectionLine | _generic_ |
| Quarantine | `ReleaseQuarantinedStockCommand` | QuarantineRelease | _generic_ |
| Quotations | `AwardQuotationLinesCommand` † | SupplierQuotation | {Lines.Count} line(s) awarded on quotation {QuotationId} |
| Quotations | `CaptureSupplierQuotationCommand` | SupplierQuotation | Quotation captured from supplier {SupplierId} for RFQ {RequestForQuotationId} |
| Recalls | `ActivateProductRecallCommand` | ProductRecall | _generic_ |
| Recalls | `CancelProductRecallCommand` | ProductRecall | _generic_ |
| Recalls | `CloseProductRecallCommand` | ProductRecall | _generic_ |
| Recalls | `CreateProductRecallCommand` | ProductRecall | _generic_ |
| Replenishment | `AcceptReplenishmentSuggestionCommand` | ReplenishmentSuggestion | _generic_ |
| Replenishment | `CreateKanbanBinCommand` | KanbanBin | _generic_ |
| Replenishment | `CreateStockParLevelCommand` | StockParLevel | _generic_ |
| Replenishment | `DeactivateStockParLevelCommand` | StockParLevel | _generic_ |
| Replenishment | `DismissReplenishmentSuggestionCommand` | ReplenishmentSuggestion | _generic_ |
| Replenishment | `EmptyKanbanBinCommand` | KanbanBin | _generic_ |
| Replenishment | `GenerateReplenishmentSuggestionsCommand` | ReplenishmentSuggestion | _generic_ |
| Replenishment | `MarkKanbanBinReplenishingCommand` | KanbanBin | _generic_ |
| Replenishment | `RefillKanbanBinCommand` | KanbanBin | _generic_ |
| Replenishment | `UpdateStockParLevelCommand` | StockParLevel | _generic_ |
| Reservations | `ConvertReservationToIssueCommand` | StockReservation | _generic_ |
| Reservations | `CreateStockReservationCommand` | StockReservation | _generic_ |
| Reservations | `ReleaseStockReservationCommand` | StockReservation | _generic_ |
| Returns | `CancelReturnCommand` | ReturnTransaction | _generic_ |
| Returns | `CreateReturnCommand` | ReturnTransaction | _generic_ |
| Returns | `PostReturnCommand` | ReturnTransaction | _generic_ |
| Rfid | `BindRfidTagCommand` | RfidTag | _generic_ |
| Rfid | `RegisterRfidTagCommand` | RfidTag | _generic_ |
| Rfid | `RetireRfidTagCommand` | RfidTag | _generic_ |
| Rfqs | `AmendRfqCommand` | RequestForQuotation | RFQ {Id} amended |
| Rfqs | `CancelRfqCommand` | RequestForQuotation | RFQ {Id} cancelled |
| Rfqs | `CloseRfqCommand` | RequestForQuotation | RFQ {Id} closed |
| Rfqs | `CreateRfqCommand` | RequestForQuotation | RFQ created |
| Rfqs | `RecordRfqInvitationResponseCommand` | RequestForQuotation | Supplier {SupplierId} responded to RFQ {Id} |
| Rfqs | `SendRfqCommand` | RequestForQuotation | RFQ {Id} sent to suppliers |
| StockTransfers | `ApproveStockTransferCommand` | StockTransfer | _generic_ |
| StockTransfers | `CloseStockTransferCommand` | StockTransfer | _generic_ |
| StockTransfers | `CreateStockTransferCommand` | StockTransfer | _generic_ |
| StockTransfers | `DispatchStockTransferCommand` | StockTransfer | _generic_ |
| StockTransfers | `ReceiveStockTransferCommand` | StockTransfer | _generic_ |
| StockTransfers | `ResolveTransferDiscrepancyCommand` | StockTransferLine | _generic_ |
| SupplierContracts | `ActivateSupplierContractCommand` | SupplierContract | _generic_ |
| SupplierContracts | `AddSupplierContractLineCommand` | SupplierContract | _generic_ |
| SupplierContracts | `AddVolumeBreakCommand` | SupplierContract | _generic_ |
| SupplierContracts | `CreateSupplierContractCommand` | SupplierContract | _generic_ |
| SupplierContracts | `RepriceSupplierContractLineCommand` | SupplierContract | _generic_ |
| SupplierContracts | `SetSupplierStandingCommand` | Supplier | _generic_ |
| SupplierContracts | `TerminateSupplierContractCommand` | SupplierContract | _generic_ |
| SupplierItems | `CreateSupplierItemCommand` | SupplierItem | Supplier {SupplierId} listed for item {ItemId} |
| SupplierItems | `RemoveSupplierItemCommand` | SupplierItem | Supplier item {Id} removed |
| SupplierItems | `UpdateSupplierItemCommand` | SupplierItem | Supplier item {Id} updated |
| SupplierReturns | `CancelSupplierReturnCommand` | SupplierReturn | _generic_ |
| SupplierReturns | `CompleteSupplierReturnCommand` | SupplierReturn | _generic_ |
| SupplierReturns | `CreateSupplierReturnCommand` | SupplierReturn | _generic_ |
| Suppliers | `CreateSupplierCommand` | Supplier | Supplier {Code} created |
| Suppliers | `SetSupplierActiveCommand` | Supplier | Supplier {Id} {(IsActive ? activated : deactivated)} |
| Suppliers | `UpdateSupplierCommand` | Supplier | Supplier {Id} updated |
| ThreeWayMatch | `CaptureInvoiceReferenceCommand` | PurchaseInvoiceReference | _generic_ |
| UnitsOfMeasure | `CreateUnitOfMeasureCommand` | UnitOfMeasure | Unit of measure {Code} created |
| UnitsOfMeasure | `SetUnitOfMeasureActiveCommand` | UnitOfMeasure | Unit of measure {Id} {(IsActive ? activated : deactivated)} |
| UnitsOfMeasure | `UpdateUnitOfMeasureCommand` | UnitOfMeasure | Unit of measure {Id} updated |
| WarehouseLocations | `CreateWarehouseLocationCommand` | WarehouseLocation | Location {Code} created in warehouse {WarehouseId} |
| WarehouseLocations | `SetWarehouseLocationActiveCommand` | WarehouseLocation | Location {Id} {(IsActive ? activated : deactivated)} |
| WarehouseLocations | `UpdateWarehouseLocationCommand` | WarehouseLocation | Location {Id} updated |
| Warehouses | `CreateWarehouseCommand` | Warehouse | _generic_ |
| Warehouses | `SetWarehouseActiveCommand` | Warehouse | _generic_ |
| Warehouses | `UpdateWarehouseCommand` | Warehouse | _generic_ |
| Warehouses | `UpdateWarehouseManagerCommand` | Warehouse | _generic_ |
| WarehouseTransfers | `CreateWarehouseTransferCommand` | WarehouseTransfer | _generic_ |
| WarehouseTransfers | `VoidWarehouseTransferCommand` | WarehouseTransfer | _generic_ |

† summary read after the handler ran (`IAuditSummaryProvider`). _generic_ = "<Command> executed successfully."
