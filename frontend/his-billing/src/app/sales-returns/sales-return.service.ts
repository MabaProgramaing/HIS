import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface SalesReturnLine {
  id: string;
  lineNumber: number;
  salesInvoiceLineId: string;
  itemId: string | null;
  quantity: number;
  netAmount: number;
  taxAmount: number;
  restocked: boolean;
}

export interface SalesReturn {
  id: string;
  number: string;
  salesInvoiceId: string;
  salesInvoiceNumber: string;
  customerId: string;
  returnDate: string;
  notes: string | null;
  deliveryNoteId: string | null;
  warehouseId: string | null;
  netAmount: number;
  taxAmount: number;
  amount: number;
  journalEntryId: string;
  lines: SalesReturnLine[];
}

export interface ReturnableInvoiceLine {
  salesInvoiceLineId: string;
  lineNumber: number;
  itemId: string | null;
  description: string | null;
  quantity: number;
  returnedQuantity: number;
  returnableQuantity: number;
}

export interface CreateSalesReturnRequest {
  salesInvoiceId: string;
  fiscalPeriodId: string;
  returnDate: string;
  lines: { salesInvoiceLineId: string; quantity: number }[];
  notes: string | null;
}

/** Sales returns against posted invoices (spec §184, §186). */
@Injectable({ providedIn: 'root' })
export class SalesReturnService {
  private readonly apiClient = inject(ApiClient);

  list(salesInvoiceId: string | null = null): Observable<SalesReturn[]> {
    return this.apiClient.get<SalesReturn[]>('/billing/sales-returns', { salesInvoiceId: salesInvoiceId ?? undefined });
  }

  returnable(salesInvoiceId: string): Observable<ReturnableInvoiceLine[]> {
    return this.apiClient.get<ReturnableInvoiceLine[]>(`/billing/sales-returns/returnable/${salesInvoiceId}`);
  }

  create(request: CreateSalesReturnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/sales-returns', request, idempotencyKey);
  }
}
