import { Injectable, inject } from '@angular/core';
import { Observable, from, switchMap } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { Passkey } from './webauthn.models';
import { attestationCredentialToJson, toCredentialCreationOptions } from './webauthn.util';

/** Self-service passkey management (Bearer-token authenticated) -- registering, listing, and removing the caller's own passkeys. Login with a passkey is a separate, unauthenticated ceremony owned by AuthService. */
@Injectable({ providedIn: 'root' })
export class WebAuthnService {
  private readonly apiClient = inject(ApiClient);

  readonly isSupported = typeof window !== 'undefined' && !!window.PublicKeyCredential;

  list(): Observable<readonly Passkey[]> {
    return this.apiClient.get<readonly Passkey[]>('/auth/passkeys');
  }

  delete(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/auth/passkeys/${id}`);
  }

  /** Runs the full ceremony: fetch options, prompt the platform authenticator, then confirm with the server. */
  register(nickname: string): Observable<void> {
    return this.apiClient.post<Record<string, unknown>>('/auth/passkeys/register/begin', {}).pipe(
      switchMap((options) => from(navigator.credentials.create(toCredentialCreationOptions(options)))),
      switchMap((credential) => {
        if (!credential) {
          throw new Error('Passkey creation was cancelled.');
        }

        const attestationResponseJson = attestationCredentialToJson(credential as PublicKeyCredential);
        return this.apiClient.post<void>('/auth/passkeys/register/complete', { attestationResponseJson, nickname });
      }),
    );
  }
}
