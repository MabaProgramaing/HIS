import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ClientApplication,
  CreateClientApplicationRequest,
  GrantableScope,
  IntegrationAuditEntry,
  IssuedApiKey,
  UpdateClientApplicationRequest,
} from './integration.models';

const BASE = '/integrations/client-applications';

@Injectable({ providedIn: 'root' })
export class IntegrationService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<ClientApplication[]> {
    return this.apiClient.get<ClientApplication[]>(BASE);
  }

  scopes(): Observable<GrantableScope[]> {
    return this.apiClient.get<GrantableScope[]>(`${BASE}/scopes`);
  }

  audit(limit = 50): Observable<IntegrationAuditEntry[]> {
    return this.apiClient.get<IntegrationAuditEntry[]>(`${BASE}/audit`, { limit });
  }

  create(request: CreateClientApplicationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(BASE, request, idempotencyKey);
  }

  update(id: string, request: UpdateClientApplicationRequest): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}`, request);
  }

  setAccessLimits(id: string, allowedIpRanges: string[], rateLimitPerMinute: number | null): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}/access-limits`, { allowedIpRanges, rateLimitPerMinute });
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}/active`, { isActive });
  }

  issueKey(id: string, label: string | null, expiresInDays: number | null): Observable<IssuedApiKey> {
    return this.apiClient.post<IssuedApiKey>(`${BASE}/${id}/keys`, { label, expiresInDays });
  }

  rotateKey(id: string, keyId: string, graceHours: number): Observable<IssuedApiKey> {
    return this.apiClient.post<IssuedApiKey>(`${BASE}/${id}/keys/${keyId}/rotate`, { graceHours });
  }

  revokeKey(id: string, keyId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}/keys/${keyId}/revoke`, { reason });
  }
}
