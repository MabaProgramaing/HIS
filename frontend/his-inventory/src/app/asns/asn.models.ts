/**
 * Advance shipping notices — a supplier's statement of what is coming against a purchase order,
 * before it arrives. Mirrors the HIS-008 DTOs.
 */
export type AsnStatus = 'Draft' | 'Announced' | 'Received' | 'Cancelled';

export const ASN_STATUSES: AsnStatus[] = ['Draft', 'Announced', 'Received', 'Cancelled'];

export interface AsnLine {
  id: string;
  purchaseOrderLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  announcedQuantity: number;
  sscc: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
}

export interface Asn {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierId: string;
  supplierName: string;
  warehouseId: string;
  warehouseName: string;
  status: AsnStatus;
  expectedArrivalDate: string;
  carrierReference: string | null;
  supplierReference: string | null;
  notes: string | null;
  announcedAt: string | null;
  goodsReceiptId: string | null;
  goodsReceiptNumber: string | null;
  receivedAt: string | null;
  cancelledAt: string | null;
  createdAt: string;
  lines: AsnLine[];
}

export interface AsnSummary {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierId: string;
  supplierName: string;
  warehouseId: string;
  warehouseName: string;
  status: AsnStatus;
  expectedArrivalDate: string;
  carrierReference: string | null;
  lineCount: number;
  totalAnnouncedQuantity: number;
  goodsReceiptId: string | null;
  createdAt: string;
}

export interface CreateAsnLineInput {
  purchaseOrderLineId: string;
  announcedQuantity: number;
  sscc: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
}

export interface CreateAsnRequest {
  purchaseOrderId: string;
  expectedArrivalDate: string;
  carrierReference: string | null;
  supplierReference: string | null;
  notes: string | null;
  lines: CreateAsnLineInput[];
}

export interface AddAsnLineRequest extends CreateAsnLineInput {
  id: string;
}

export interface ReceiveAsnRequest {
  id: string;
  deliveryNoteNumber: string | null;
  notes: string | null;
}
