import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';

/** Self-service account actions (Bearer-token authenticated) beyond MFA -- currently just password change. */
@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly apiClient = inject(ApiClient);

  changePassword(currentPassword: string, newPassword: string): Observable<void> {
    return this.apiClient.post<void>('/auth/change-password', { currentPassword, newPassword });
  }
}
