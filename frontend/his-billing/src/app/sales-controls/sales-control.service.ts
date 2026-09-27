import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type SalesControlAction = 'Warn' | 'Block' | 'RequireApproval';

export type SalesControlDocumentType = 'SalesOrder' | 'SalesInvoice';

export type SalesControlApprovalStatus = 'Pending' | 'Approved' | 'Rejected' | 'Overridden';

export const SALES_CONTROL_ACTION_OPTIONS: { value: SalesControlAction; label: string }[] = [
  { value: 'Warn', label: 'Warn' },
  { value: 'Block', label: 'Block (override only)' },
  { value: 'RequireApproval', label: 'Require approval' },
];

/** The system-wide sales controls (spec §124-125); null thresholds are not enforced. */
export interface SalesControlPolicy {
  minimumMarginPercent: number | null;
  maximumDiscountPercent: number | null;
  manualDiscountApprovalPercent: number | null;
  flagLossMakingSales: boolean;
  action: SalesControlAction;
  isConfigured: boolean;
}

export interface ItemSalesControl {
  itemId: string;
  itemCode: string;
  itemName: string;
  /** In the base currency. */
  minimumPrice: number | null;
  isRestricted: boolean;
}

export interface SalesControlApproval {
  id: string;
  documentType: SalesControlDocumentType;
  documentId: string;
  documentNumber: string;
  customerId: string;
  customerName: string;
  documentAmount: number;
  breaches: string;
  status: SalesControlApprovalStatus;
  requestedAt: string;
  requestedBy: string | null;
  decidedAt: string | null;
  decisionReason: string | null;
}

@Injectable({ providedIn: 'root' })
export class SalesControlService {
  private readonly apiClient = inject(ApiClient);

  policy(): Observable<SalesControlPolicy> {
    return this.apiClient.get<SalesControlPolicy>('/billing/sales-controls/policy');
  }

  setPolicy(policy: Omit<SalesControlPolicy, 'isConfigured'>): Observable<void> {
    return this.apiClient.put<void>('/billing/sales-controls/policy', policy);
  }

  items(): Observable<ItemSalesControl[]> {
    return this.apiClient.get<ItemSalesControl[]>('/billing/sales-controls/items');
  }

  setItem(itemId: string, minimumPrice: number | null, isRestricted: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/sales-controls/items/${itemId}`, { minimumPrice, isRestricted });
  }

  approvals(): Observable<SalesControlApproval[]> {
    return this.apiClient.get<SalesControlApproval[]>('/billing/sales-controls/approvals');
  }

  requestApproval(documentType: SalesControlDocumentType, documentId: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/sales-controls/approvals', { documentType, documentId }, idempotencyKey);
  }
}
