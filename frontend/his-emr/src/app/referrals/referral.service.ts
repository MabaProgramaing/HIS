import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PendingReferralWorklistItem, CreateReferralRequest, Referral, ReferralStatus } from './referral.models';

@Injectable({ providedIn: 'root' })
export class ReferralService {
  private readonly apiClient = inject(ApiClient);

  getPendingWorklist(): Observable<PendingReferralWorklistItem[]> {
    return this.apiClient.get<PendingReferralWorklistItem[]>('/emr/referrals/pending-worklist');
  }

  listForPatient(patientId: string, afterId: string | null, pageSize = 20, status?: ReferralStatus): Observable<PaginatedResponse<Referral>> {
    return this.apiClient.get<PaginatedResponse<Referral>>(`/emr/referrals/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      status,
    });
  }

  create(request: CreateReferralRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/referrals', request, crypto.randomUUID());
  }

  accept(id: string, receivingProviderId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/referrals/${id}/accept`, { receivingProviderId });
  }

  complete(id: string, outcome: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/referrals/${id}/complete`, { outcome });
  }

  decline(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/referrals/${id}/decline`, { reason, reasonItemId });
  }

  cancel(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/referrals/${id}/cancel`, { reason, reasonItemId });
  }
}
