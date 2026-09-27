import { InvoiceLineDiscount } from '../discounts/discount.models';
import { InvoiceDiscountRequest, InvoiceDiscountType } from '../shared/invoice-lines-editor.component';
import { SalesInvoiceLineRequest } from '../sales-invoices/sales-invoice.models';

/** A quotation or sales order line. The progress quantities are always zero on a quotation. */
export interface SalesDocumentLine {
  id: string;
  lineNumber: number;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  description: string | null;
  quantity: number;
  unitPrice: number;
  discountType: InvoiceDiscountType | null;
  discountValue: number;
  discountAmount: number;
  netAmount: number;
  revenueAccountId: string | null;
  taxCodeId: string | null;
  taxGroupId: string | null;
  taxAmount: number;
  lineTotal: number;
  discount: InvoiceLineDiscount;
  reservedQuantity: number;
  deliveredQuantity: number;
  invoicedQuantity: number;
}

export type QuotationStatus = 'Draft' | 'Sent' | 'Accepted' | 'Rejected' | 'Expired' | 'Superseded' | 'Converted' | 'Cancelled' | 'PendingApproval';

export type QuotationAction = 'send' | 'accept' | 'reject' | 'expire' | 'cancel';

export interface Quotation {
  id: string;
  number: string;
  revision: number;
  previousRevisionId: string | null;
  customerId: string;
  customerCode: string;
  customerName: string;
  quotationDate: string;
  validUntil: string;
  description: string | null;
  contractId: string | null;
  salespersonId: string | null;
  discountRuleSetId: string | null;
  headerDiscountType: InvoiceDiscountType | null;
  headerDiscountValue: number;
  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  total: number;
  status: QuotationStatus;
  sentAt: string | null;
  closedAt: string | null;
  salesOrderId: string | null;
  lines: SalesDocumentLine[];
}

export interface CreateQuotationRequest extends InvoiceDiscountRequest {
  /** The group company making the sale (spec §47). */
  companyId?: string | null;
  customerId: string;
  quotationDate: string;
  validUntil: string;
  description: string | null;
  lines: SalesInvoiceLineRequest[];
  contractId: string | null;
  salespersonId: string | null;
}

export interface ConvertToOrderRequest {
  orderDate: string;
  warehouseId: string | null;
  requestedDeliveryDate: string | null;
  acceptPricingChanges: boolean;
}

export type SalesOrderStatus =
  | 'Draft'
  | 'Submitted'
  | 'PendingApproval'
  | 'Confirmed'
  | 'Reserved'
  | 'PartiallyDelivered'
  | 'Delivered'
  | 'Invoiced'
  | 'Cancelled';

export interface SalesOrder {
  id: string;
  number: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  orderDate: string;
  warehouseId: string | null;
  warehouseName: string | null;
  requestedDeliveryDate: string | null;
  sourceQuotationId: string | null;
  description: string | null;
  contractId: string | null;
  salespersonId: string | null;
  discountRuleSetId: string | null;
  headerDiscountType: InvoiceDiscountType | null;
  headerDiscountValue: number;
  subtotal: number;
  discountTotal: number;
  taxTotal: number;
  total: number;
  status: SalesOrderStatus;
  confirmedAt: string | null;
  cancelledAt: string | null;
  lines: SalesDocumentLine[];
}

export interface CreateSalesOrderRequest extends InvoiceDiscountRequest {
  /** The group company making the sale (spec §47). */
  companyId?: string | null;
  customerId: string;
  orderDate: string;
  warehouseId: string | null;
  requestedDeliveryDate: string | null;
  description: string | null;
  lines: SalesInvoiceLineRequest[];
  contractId: string | null;
  salespersonId: string | null;
}

/** Spec §126: what is physically here, what is held for orders, what can still be promised, and what is on its way. */
export interface SalesItemAvailability {
  itemId: string;
  warehouseId: string;
  onHand: number;
  reserved: number;
  available: number;
  incoming: number;
}

export interface RaiseInvoiceRequest {
  fiscalPeriodId: string;
  invoiceDate: string;
  /** Set only after a first attempt reported that today's discounts or tax price the lines differently. */
  acceptPricingChanges: boolean;
}

export type DeliveryNoteStatus = 'Delivered' | 'Invoiced' | 'Voided';

export interface DeliveryNoteLine {
  id: string;
  lineNumber: number;
  salesOrderLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  orderedQuantity: number;
  quantity: number;
  /** What the customer has sent back of it since. */
  returnedQuantity: number;
}

export interface DeliveryNote {
  id: string;
  number: string;
  salesOrderId: string;
  salesOrderNumber: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  warehouseId: string;
  warehouseName: string;
  deliveryDate: string;
  notes: string | null;
  status: DeliveryNoteStatus;
  salesInvoiceId: string | null;
  salesInvoiceNumber: string | null;
  lines: DeliveryNoteLine[];
}

export interface CreateDeliveryNoteRequest {
  salesOrderId: string;
  deliveryDate: string;
  notes: string | null;
  /** Null ships everything still open on the order. */
  lines: { salesOrderLineId: string; quantity: number }[] | null;
  /** Use the override permission when the customer is over their credit limit. */
  overrideCreditLimit?: boolean;
}

export interface SalesReturnRequest {
  returnDate: string;
  fiscalPeriodId: string;
  lines: { deliveryNoteLineId: string; quantity: number }[];
  reason: string | null;
}

export interface SalesReturn {
  id: string;
  number: string;
  deliveryNoteId: string;
  deliveryNoteNumber: string;
  salesInvoiceId: string;
  salesInvoiceNumber: string;
  customerName: string;
  returnDate: string;
  reason: string | null;
  customerCreditNoteId: string | null;
  creditAmount: number;
  lines: { id: string; lineNumber: number; itemCode: string; quantity: number; unitCost: number }[];
}

export interface WarehouseLookup {
  id: string;
  code: string;
  name: string;
}

/** The error code a conversion returns when today's pricing no longer matches what was agreed. */
export const PRICING_CHANGED_CODES = ['SalesOrder.PricingChanged', 'SalesInvoice.PricingChanged'];
