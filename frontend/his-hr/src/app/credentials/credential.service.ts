import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateCredentialRequest, Credential, CredentialDetail, RenewCredentialRequest, UpdateCredentialRequest } from './credential.models';

@Injectable({ providedIn: 'root' })
export class CredentialService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    category: number | null,
    status: string | null,
    currentVersionOnly: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Credential>> {
    return this.apiClient.get<OffsetPagedResponse<Credential>>('/hr/credentials', {
      employeeId: employeeId ?? undefined,
      category: category ?? undefined,
      status: status ?? undefined,
      currentVersionOnly,
      pageNumber,
      pageSize,
    });
  }

  expiring(daysAhead: number, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Credential>> {
    return this.apiClient.get<OffsetPagedResponse<Credential>>('/hr/credentials/expiring', { daysAhead, pageNumber, pageSize });
  }

  getById(id: string): Observable<CredentialDetail> {
    return this.apiClient.get<CredentialDetail>(`/hr/credentials/${id}`);
  }

  create(request: CreateCredentialRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/credentials', request, idempotencyKey);
  }

  update(request: UpdateCredentialRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/${request.id}`, request);
  }

  renew(request: RenewCredentialRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/credentials/${request.credentialId}/renew`, request, idempotencyKey);
  }

  submitForVerification(id: string, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/credentials/${id}/submit`, {}, idempotencyKey);
  }

  startVerification(verificationId: string, method: string | null, source: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/verifications/${verificationId}/start`, { method, source });
  }

  completeVerification(
    verificationId: string,
    verificationResult: number,
    evidenceNotes: string | null,
    isPrimarySourceVerified: boolean,
  ): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/verifications/${verificationId}/complete`, {
      verificationResult,
      evidenceNotes,
      isPrimarySourceVerified,
    });
  }

  suspend(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/${id}/suspend`, {});
  }

  reinstate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/${id}/reinstate`, {});
  }

  revoke(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/${id}/revoke`, {});
  }

  markExpired(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/credentials/${id}/mark-expired`, {});
  }
}
