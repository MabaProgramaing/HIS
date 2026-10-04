export type NumberingDocumentType = 'SalesInvoice' | 'PurchaseInvoice' | 'Quotation' | 'SalesOrder' | 'DeliveryNote' | 'SalesReturn';

export interface NumberingSequence {
  id: string;
  documentType: NumberingDocumentType;
  fiscalYearId: string;
  yearLabel: string;
  prefix: string;
  nextValue: number;
  padding: number;
  isActive: boolean;
}

export interface CreateNumberingSequenceRequest {
  documentType: NumberingDocumentType;
  fiscalYearId: string;
  prefix: string;
  padding: number;
  startingValue: number;
}
