import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';

/** Account/password actions beyond MFA. changePassword requires a session; forgotPassword/resetPassword are the unauthenticated recovery path for someone who's locked out. */
@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly apiClient = inject(ApiClient);

  changePassword(currentPassword: string, newPassword: string): Observable<void> {
    return this.apiClient.post<void>('/auth/change-password', { currentPassword, newPassword });
  }

  /** Always resolves, whether or not the email matched an account -- the backend deliberately doesn't reveal which. */
  forgotPassword(email: string): Observable<void> {
    return this.apiClient.post<void>('/auth/forgot-password', { email });
  }

  resetPassword(token: string, newPassword: string): Observable<void> {
    return this.apiClient.post<void>('/auth/reset-password', { token, newPassword });
  }
}
