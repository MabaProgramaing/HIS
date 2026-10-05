import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatePharmacyAuthorizationRequest,
  PharmacyAuthorizationRequest,
  RecordEmergencyOverrideRequest,
} from './authorization.models';

/**
 * Requests pharmacy raises for somebody else to decide (spec §3.2, §3.3, §6; HIS-085). The decision
 * itself happens in the shared workflow platform; this is pharmacy's side of the conversation and
 * the link across to the task.
 */
@Injectable({ providedIn: 'root' })
export class PharmacyAuthorizationService {
  private readonly apiClient = inject(ApiClient);

  list(
    options: { pharmacyOrderId?: string | null; mineOnly?: boolean; openOnly?: boolean } = {},
  ): Observable<PharmacyAuthorizationRequest[]> {
    return this.apiClient.get<PharmacyAuthorizationRequest[]>('/pharmacy/authorizations', {
      pharmacyOrderId: options.pharmacyOrderId ?? undefined,
      mineOnly: options.mineOnly ?? undefined,
      openOnly: options.openOnly ?? undefined,
    });
  }

  create(request: CreatePharmacyAuthorizationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/authorizations', request);
  }

  submit(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/authorizations/${id}/submit`, {});
  }

  /** Sends a submitted request back to its requester for more information (reviewer only, not the requester). */
  returnForInformation(id: string, reason: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/authorizations/${id}/return`, { reason });
  }

  /** Withdraws the caller's own undecided request, with the reason it is being withdrawn. */
  cancel(id: string, reason: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/authorizations/${id}/cancel`, { reason });
  }

  emergencyOverride(request: RecordEmergencyOverrideRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/authorizations/emergency-override', request);
  }
}
