import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PharmacyCredentialStatus } from './credentials.models';

/** Who may do pharmacy work, and why not (spec §42; HIS-098). */
@Injectable({ providedIn: 'root' })
export class PharmacyCredentialsService {
  private readonly apiClient = inject(ApiClient);

  board(blockedOnly = false): Observable<PharmacyCredentialStatus[]> {
    return this.apiClient.get<PharmacyCredentialStatus[]>('/pharmacy/credentials', { blockedOnly });
  }

  suspend(appUserId: string, reason: string, effectiveFrom: string | null = null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/credentials/suspensions', {
      appUserId,
      reason,
      effectiveFrom,
    });
  }

  lift(suspensionId: string, reason: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/credentials/suspensions/${suspensionId}/lift`, { reason });
  }
}
