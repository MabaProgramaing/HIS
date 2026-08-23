import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { Session } from '../admin/admin.models';

/** Self-service session/device management -- lists and revokes the caller's own refresh-token families. */
@Injectable({ providedIn: 'root' })
export class SessionsService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<readonly Session[]> {
    return this.apiClient.get<readonly Session[]>('/auth/sessions');
  }

  revoke(sessionId: string): Observable<void> {
    return this.apiClient.delete<void>(`/auth/sessions/${sessionId}`);
  }

  revokeOthers(): Observable<void> {
    return this.apiClient.post<void>('/auth/sessions/revoke-others', {});
  }

  revokeAll(): Observable<void> {
    return this.apiClient.post<void>('/auth/sessions/revoke-all', {});
  }

  markCompromised(sessionId: string): Observable<void> {
    return this.apiClient.post<void>(`/auth/sessions/${sessionId}/compromised`, {});
  }
}
