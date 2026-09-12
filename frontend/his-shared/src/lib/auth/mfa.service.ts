import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { EnableMfaResponse, MfaSetupResponse } from './auth.models';

export interface CurrentUserProfile {
  userId: string;
  username: string;
  isMfaEnabled: boolean;
  roles: readonly string[];
  /** The facility the caller belongs to through their position; null with no linked employee. Whether it restricts them is each module's own permission. */
  facilityId: string | null;
  facilityName: string | null;
  facilityArabicName: string | null;
}

/** Self-service MFA management -- setup/enable/disable act on the caller's own account (Bearer-token authenticated, not the SKIP_AUTH cookie flow AuthService uses for login/refresh). */
@Injectable({ providedIn: 'root' })
export class MfaService {
  private readonly apiClient = inject(ApiClient);

  getMyProfile(): Observable<CurrentUserProfile> {
    return this.apiClient.get<CurrentUserProfile>('/auth/me');
  }

  setup(): Observable<MfaSetupResponse> {
    return this.apiClient.post<MfaSetupResponse>('/auth/mfa/setup', {});
  }

  enable(code: string): Observable<EnableMfaResponse> {
    return this.apiClient.post<EnableMfaResponse>('/auth/mfa/enable', { code });
  }

  disable(currentPassword: string): Observable<void> {
    return this.apiClient.post<void>('/auth/mfa/disable', { currentPassword });
  }
}
