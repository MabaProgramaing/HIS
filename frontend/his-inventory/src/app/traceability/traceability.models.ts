export type ConsumptionSource = 'Emr' | 'Pharmacy' | 'OperatingRoom' | 'Laboratory' | 'Manual';

export type PatientConsumptionStatus = 'Recorded' | 'Reversed';

/** Clinical links are identifiers only — inventory holds no clinical content. */
export interface PatientConsumption {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  stockSerialId: string | null;
  quantity: number;
  sourceWarehouseId: string;
  sourceWarehouseName: string;
  sourceWarehouseArabicName: string | null;
  consumedAt: string;
  source: ConsumptionSource;
  status: PatientConsumptionStatus;
  patientId: string | null;
  encounterId: string | null;
  procedureId: string | null;
  departmentId: string | null;
  costCenterReference: string | null;
  reversalReason: string | null;
  reversedAt: string | null;
}

export type TraceNodeKind =
  | 'Supplier'
  | 'PurchaseOrder'
  | 'GoodsReceipt'
  | 'QualityInspection'
  | 'StockLot'
  | 'Movement'
  | 'Consumption'
  | 'SupplierReturn';

export interface TraceNode {
  kind: TraceNodeKind;
  entityId: string;
  label: string;
  reference: string | null;
  occurredAt: string;
  quantity: number | null;
  detail: string | null;
  /** True for how the batch arrived, false for where it went. */
  isBackward: boolean;
}

export interface TraceChain {
  stockLotId: string | null;
  lotNumber: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  expiryDate: string | null;
  isRecallBlocked: boolean;
  affectedPatientCount: number;
  backward: TraceNode[];
  forward: TraceNode[];
}

export interface ReverseConsumptionRequest {
  reason: string;
  returnToStock: boolean;
  messageId: string | null;
}
