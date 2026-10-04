import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ConvertToOrderRequest,
  CreateDeliveryNoteRequest,
  CreateQuotationRequest,
  CreateSalesOrderRequest,
  DeliveryNote,
  Quotation,
  QuotationAction,
  RaiseInvoiceRequest,
  SalesItemAvailability,
  SalesOrder,
  SalesReturn,
  SalesReturnRequest,
  WarehouseLookup,
} from './sales-order.models';

/** Quotations, sales orders and delivery notes -- the order-to-cash documents before the invoice (spec §16, §187). */
@Injectable({ providedIn: 'root' })
export class SalesOrderService {
  private readonly apiClient = inject(ApiClient);

  listQuotations(): Observable<Quotation[]> {
    return this.apiClient.get<Quotation[]>('/billing/quotations');
  }

  createQuotation(request: CreateQuotationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/quotations', request, idempotencyKey);
  }

  /** Re-offers the same lines as the next revision, priced at the new date. */
  reviseQuotation(id: string, quotationDate: string, validUntil: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/quotations/${id}/revise`, { quotationDate, validUntil }, idempotencyKey);
  }

  changeQuotation(id: string, action: QuotationAction): Observable<void> {
    return this.apiClient.put<void>(`/billing/quotations/${id}/${action}`, {});
  }

  convertToOrder(id: string, request: ConvertToOrderRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/quotations/${id}/convert-to-order`, request, idempotencyKey);
  }

  listOrders(): Observable<SalesOrder[]> {
    return this.apiClient.get<SalesOrder[]>('/billing/sales-orders');
  }

  createOrder(request: CreateSalesOrderRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/sales-orders', request, idempotencyKey);
  }

  changeOrder(id: string, action: 'submit' | 'confirm' | 'reserve' | 'cancel', overrideCreditLimit = false, overrideSalesControls = false): Observable<void> {
    const flags = [overrideCreditLimit ? 'overrideCreditLimit=true' : '', overrideSalesControls ? 'overrideSalesControls=true' : ''].filter(Boolean);
    const query = flags.length > 0 ? `?${flags.join('&')}` : '';
    return this.apiClient.put<void>(`/billing/sales-orders/${id}/${action}${query}`, {});
  }

  availability(itemId: string, warehouseId: string): Observable<SalesItemAvailability> {
    return this.apiClient.get<SalesItemAvailability>('/billing/sales-orders/availability', { itemId, warehouseId });
  }

  directInvoice(orderId: string, request: RaiseInvoiceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/sales-orders/${orderId}/direct-invoice`, request, idempotencyKey);
  }

  listDeliveryNotes(salesOrderId: string | null = null): Observable<DeliveryNote[]> {
    return this.apiClient.get<DeliveryNote[]>('/billing/delivery-notes', { salesOrderId: salesOrderId ?? undefined });
  }

  createDeliveryNote(request: CreateDeliveryNoteRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/delivery-notes', request, idempotencyKey);
  }

  voidDelivery(deliveryNoteId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/delivery-notes/${deliveryNoteId}/void`, {});
  }

  recordReturn(deliveryNoteId: string, request: SalesReturnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/delivery-notes/${deliveryNoteId}/returns`, request, idempotencyKey);
  }

  listReturns(): Observable<SalesReturn[]> {
    return this.apiClient.get<SalesReturn[]>('/billing/delivery-notes/returns');
  }

  invoiceDelivery(deliveryNoteId: string, request: RaiseInvoiceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/delivery-notes/${deliveryNoteId}/invoice`, request, idempotencyKey);
  }

  /** Voids a delivery not yet invoiced: its goods go back into stock and the order re-opens and re-reserves. */
  voidDeliveryNote(deliveryNoteId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/delivery-notes/${deliveryNoteId}/void`, {});
  }

  listWarehouses(): Observable<WarehouseLookup[]> {
    return this.apiClient.get<WarehouseLookup[]>('/inventory/warehouses', { includeInactive: false });
  }
}
