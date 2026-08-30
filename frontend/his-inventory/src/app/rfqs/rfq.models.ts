export type RfqStatus = 'Draft' | 'Sent' | 'Closed' | 'Awarded' | 'Cancelled';

export type RfqInvitationResponse = 'Invited' | 'Responded' | 'Declined' | 'NoResponse';

export const RFQ_INVITATION_RESPONSES: RfqInvitationResponse[] = ['Invited', 'Responded', 'Declined', 'NoResponse'];

export type QuotationLineAwardState = 'Pending' | 'Awarded' | 'NotAwarded';

export type SupplierQuotationStatus = 'Captured' | 'Awarded' | 'PartiallyAwarded' | 'NotAwarded' | 'Expired';

export interface RfqLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  quantity: number;
  uomId: string;
  specNotes: string | null;
  sourceRequisitionLineId: string | null;
}

export interface RfqInvitation {
  id: string;
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  response: RfqInvitationResponse;
}

export interface Rfq {
  id: string;
  number: string;
  sourceRequisitionId: string | null;
  status: RfqStatus;
  version: number;
  responseDueDate: string | null;
  notes: string | null;
  createdAt: string;
  sentAt: string | null;
  lines: RfqLine[];
  invitations: RfqInvitation[];
}

export interface RfqSummary {
  id: string;
  number: string;
  status: RfqStatus;
  version: number;
  responseDueDate: string | null;
  lineCount: number;
  invitedCount: number;
  respondedCount: number;
  createdAt: string;
}

export interface CreateRfqLineInput {
  itemId: string;
  quantity: number;
  uomId: string;
  specNotes: string | null;
  sourceRequisitionLineId: string | null;
}

export interface CreateRfqRequest {
  sourceRequisitionId: string | null;
  responseDueDate: string | null;
  notes: string | null;
  lines: CreateRfqLineInput[];
  supplierIds: string[];
}

export interface SupplierQuotationLine {
  id: string;
  rfqLineId: string;
  itemId: string;
  itemCode: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
  isAvailable: boolean;
  awardState: QuotationLineAwardState;
  awardRationale: string | null;
  notes: string | null;
}

export interface SupplierQuotation {
  id: string;
  number: string;
  requestForQuotationId: string;
  rfqVersion: number;
  supplierId: string;
  supplierName: string;
  status: SupplierQuotationStatus;
  currency: string;
  validFrom: string | null;
  validUntil: string | null;
  leadTimeDays: number | null;
  paymentTerms: string | null;
  deliveryTerms: string | null;
  taxPercent: number | null;
  discountPercent: number | null;
  supplierReference: string | null;
  grossTotal: number;
  netTotal: number;
  isExpired: boolean;
  isStaleVersion: boolean;
  createdAt: string;
  lines: SupplierQuotationLine[];
}

export interface CaptureQuotationLineInput {
  rfqLineId: string;
  itemId: string;
  quantity: number;
  unitPrice: number;
  isAvailable: boolean;
  notes: string | null;
}

export interface CaptureQuotationRequest {
  requestForQuotationId: string;
  supplierId: string;
  currency: string;
  validFrom: string | null;
  validUntil: string | null;
  leadTimeDays: number | null;
  paymentTerms: string | null;
  deliveryTerms: string | null;
  taxPercent: number | null;
  discountPercent: number | null;
  supplierReference: string | null;
  lines: CaptureQuotationLineInput[];
}

export interface QuotationComparisonCell {
  quotationId: string;
  quotationNumber: string;
  supplierId: string;
  supplierName: string;
  quotationLineId: string | null;
  unitPrice: number | null;
  lineTotal: number | null;
  isAvailable: boolean;
  leadTimeDays: number | null;
  currency: string;
  isExpired: boolean;
  isStaleVersion: boolean;
  awardState: QuotationLineAwardState;
  onTimeDeliveryRate: number | null;
  priorReceiptCount: number;
}

export interface QuotationComparisonRow {
  rfqLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  quantity: number;
  offers: QuotationComparisonCell[];
}

export interface QuotationComparison {
  requestForQuotationId: string;
  rfqNumber: string;
  rfqVersion: number;
  rfqStatus: RfqStatus;
  rows: QuotationComparisonRow[];
}

export interface AwardQuotationLineInput {
  quotationLineId: string;
  rationale: string | null;
}
