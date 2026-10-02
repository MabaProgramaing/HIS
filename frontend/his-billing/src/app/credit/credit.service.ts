import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreditControlPolicy,
  CreditDocumentType,
  CreditExposure,
  CreditLimitAction,
  CreditLimitApproval,
} from './credit.models';

@Injectable({ providedIn: 'root' })
export class CreditService {
  private readonly apiClient = inject(ApiClient);

  exposures(includeInactive = false): Observable<CreditExposure[]> {
    return this.apiClient.get<CreditExposure[]>('/billing/credit/exposures', { includeInactive });
  }

  policy(): Observable<CreditControlPolicy> {
    return this.apiClient.get<CreditControlPolicy>('/billing/credit/policy');
  }

  setPolicy(limitAction: CreditLimitAction): Observable<void> {
    return this.apiClient.put<void>('/billing/credit/policy', { limitAction });
  }

  setTerms(customerId: string, creditLimit: number, creditLimitAction: CreditLimitAction | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/credit/customers/${customerId}/terms`, { creditLimit, creditLimitAction });
  }

  approvals(customerId: string | null = null): Observable<CreditLimitApproval[]> {
    return this.apiClient.get<CreditLimitApproval[]>('/billing/credit/approvals', { customerId: customerId ?? undefined });
  }

  requestApproval(documentType: CreditDocumentType, documentId: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/credit/approvals', { documentType, documentId }, idempotencyKey);
  }
}
