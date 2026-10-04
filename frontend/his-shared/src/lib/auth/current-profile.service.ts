import { Injectable, effect, inject, signal } from '@angular/core';
import { AuthService } from './auth.service';
import { CurrentUserProfile, MfaService } from './mfa.service';

/**
 * The signed-in person's profile (roles, facility) for the shell chrome -- the sidebar card shows the
 * role under the name. The access token carries permissions, not roles, so this is the one extra
 * read, made once per sign-in and dropped on sign-out; a failure leaves the card showing the name
 * alone rather than an error, because the chrome must never be the reason a page does not render.
 */
@Injectable({ providedIn: 'root' })
export class CurrentProfileService {
  private readonly authService = inject(AuthService);
  private readonly mfaService = inject(MfaService);

  private readonly _profile = signal<CurrentUserProfile | null>(null);
  readonly profile = this._profile.asReadonly();

  private loadedFor: string | null = null;

  constructor() {
    effect(() => {
      const userId = this.authService.currentUser()?.userId ?? null;

      if (userId === null) {
        this.loadedFor = null;
        this._profile.set(null);
        return;
      }

      if (this.loadedFor === userId) {
        return;
      }

      this.loadedFor = userId;
      this.mfaService.getMyProfile().subscribe({
        next: (profile) => this._profile.set(profile),
        error: () => this._profile.set(null),
      });
    });
  }
}
