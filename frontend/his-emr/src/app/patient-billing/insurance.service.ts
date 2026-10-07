import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ClaimBatch,
  ClaimBatchDetail,
  ClaimBatchStatus,
  ClaimRejection,
  ClaimSubmitResult,
  InsurancePayer,
  PayerKind,
  PayerPlanRequest,
  UnclaimedShares,
} from './patient-billing.models';

@Injectable({ providedIn: 'root' })
export class InsuranceService {
  private readonly apiClient = inject(ApiClient);
  private readonly base = '/billing/insurance';

  payers(includeInactive = false): Observable<InsurancePayer[]> {
    return this.apiClient.get<InsurancePayer[]>(`${this.base}/payers`, { includeInactive: includeInactive || undefined });
  }

  createPayer(request: { code: string; nameEn: string; nameAr: string | null; kind: PayerKind }): Observable<string> {
    return this.apiClient.post<string>(`${this.base}/payers`, request, crypto.randomUUID());
  }

  updatePayer(id: string, request: { nameEn: string; nameAr: string | null; kind: PayerKind }): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/payers/${id}`, request);
  }

  setPayerActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/payers/${id}/active`, { isActive });
  }

  createPlan(request: PayerPlanRequest & { payerId: string; code: string }): Observable<string> {
    return this.apiClient.post<string>(`${this.base}/plans`, request, crypto.randomUUID());
  }

  updatePlan(id: string, request: PayerPlanRequest): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/plans/${id}`, request);
  }

  setPlanActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/plans/${id}/active`, { isActive });
  }

  setPolicy(patientId: string, request: { planId: string; memberNumber: string; validFrom: string; validTo: string | null }): Observable<string> {
    return this.apiClient.put<string>(`${this.base}/patients/${patientId}/policy`, request);
  }

  endPolicy(patientId: string): Observable<void> {
    return this.apiClient.delete<void>(`${this.base}/patients/${patientId}/policy`);
  }

  setApproval(chargeId: string, approvalNumber: string | null): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/charges/${chargeId}/approval`, { approvalNumber });
  }

  unclaimed(): Observable<UnclaimedShares[]> {
    return this.apiClient.get<UnclaimedShares[]>(`${this.base}/claims/unclaimed`);
  }

  claims(filter: { payerId?: string | null; status?: ClaimBatchStatus | null } = {}): Observable<ClaimBatch[]> {
    return this.apiClient.get<ClaimBatch[]>(`${this.base}/claims`, { payerId: filter.payerId ?? undefined, status: filter.status ?? undefined });
  }

  claim(id: string): Observable<ClaimBatchDetail> {
    return this.apiClient.get<ClaimBatchDetail>(`${this.base}/claims/${id}`);
  }

  createClaim(payerId: string, periodFrom: string, periodTo: string): Observable<string> {
    return this.apiClient.post<string>(`${this.base}/claims`, { payerId, periodFrom, periodTo }, crypto.randomUUID());
  }

  deleteClaim(id: string): Observable<void> {
    return this.apiClient.delete<void>(`${this.base}/claims/${id}`);
  }

  removeLine(id: string, chargeId: string): Observable<void> {
    return this.apiClient.delete<void>(`${this.base}/claims/${id}/lines/${chargeId}`);
  }

  submit(id: string, post: boolean): Observable<ClaimSubmitResult> {
    return this.apiClient.post<ClaimSubmitResult>(`${this.base}/claims/${id}/submit`, { post }, crypto.randomUUID());
  }

  settle(id: string, rejections: ClaimRejection[]): Observable<void> {
    return this.apiClient.post<void>(`${this.base}/claims/${id}/settle`, { rejections }, crypto.randomUUID());
  }

  pay(id: string, amount: number, cashAccountId: string, reference: string | null): Observable<string> {
    return this.apiClient.post<string>(`${this.base}/claims/${id}/payments`, { amount, cashAccountId, reference }, crypto.randomUUID());
  }
}
