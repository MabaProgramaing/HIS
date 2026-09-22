import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddTaxGroupMemberRequest,
  CreateTaxCodeRequest,
  CreateTaxGroupRequest,
  RecordTaxTransactionRequest,
  TaxCode,
  TaxGroup,
  TaxSummary,
  TaxTransaction,
} from './tax.models';

@Injectable({ providedIn: 'root' })
export class TaxService {
  private readonly apiClient = inject(ApiClient);

  listCodes(includeInactive = false): Observable<TaxCode[]> {
    return this.apiClient.get<TaxCode[]>('/billing/tax-codes', { includeInactive });
  }

  createCode(request: CreateTaxCodeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/tax-codes', request, idempotencyKey);
  }

  setCodeActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/tax-codes/${id}/active`, { isActive });
  }

  listTransactions(fiscalPeriodId: string | null = null): Observable<TaxTransaction[]> {
    return this.apiClient.get<TaxTransaction[]>('/billing/tax-transactions', { fiscalPeriodId: fiscalPeriodId ?? undefined });
  }

  recordTransaction(request: RecordTaxTransactionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/tax-transactions', request, idempotencyKey);
  }

  summary(fiscalPeriodId: string): Observable<TaxSummary> {
    return this.apiClient.get<TaxSummary>('/billing/tax-transactions/summary', { fiscalPeriodId });
  }

  listGroups(includeInactive = false): Observable<TaxGroup[]> {
    return this.apiClient.get<TaxGroup[]>('/billing/tax-groups', { includeInactive });
  }

  createGroup(request: CreateTaxGroupRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/tax-groups', request, idempotencyKey);
  }

  addGroupMember(groupId: string, request: AddTaxGroupMemberRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/tax-groups/${groupId}/members`, request, idempotencyKey);
  }

  setGroupActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/tax-groups/${id}/active`, { isActive });
  }
}
