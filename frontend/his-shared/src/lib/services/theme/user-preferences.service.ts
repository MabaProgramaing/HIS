import { DestroyRef, Injectable, Injector, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Subject, catchError, debounceTime, distinctUntilChanged, switchMap } from 'rxjs';
import { AuthService } from '../../auth/auth.service';
import { ApiClient } from '../../http/api-client.service';
import { AppDensity, DensityService, isAppDensity } from './density.service';
import { ThemePreference, ThemeService, isThemePreference } from './theme.service';

/** The wire shape of `GET/PUT users/me/preferences`. */
export interface UserUiPreferences {
  theme: ThemePreference;
  density: AppDensity;
}

export const USER_PREFERENCES_PATH = '/users/me/preferences';

/** How long a run of clicks is left to settle before the last state goes to the server. */
export const USER_PREFERENCES_SAVE_DEBOUNCE_MS = 600;

/**
 * Keeps theme and density per user (HIS-070). localStorage gives the first paint; once someone is
 * signed in, the server copy wins (it follows them to another browser or module app), and every
 * later change is written back, debounced so a person walking the theme cycle causes one write.
 * A failed read or write is not an error the user sees -- the local copy still applies -- and a
 * user who signs out leaves the last preference on the device, which is what a shared workstation
 * wants until the next person signs in and their own arrives.
 */
@Injectable({ providedIn: 'root' })
export class UserPreferencesService {
  private readonly apiClient = inject(ApiClient);
  private readonly authService = inject(AuthService);
  private readonly theme = inject(ThemeService);
  private readonly density = inject(DensityService);
  private readonly destroyRef = inject(DestroyRef);
  // The effects below are created from start(), i.e. from whichever shell component called it; they
  // belong to the root service, not to that component, so they are pinned to the root injector.
  private readonly injector = inject(Injector);

  /** The last state known to match the server; null until a signed-in user's copy has arrived. */
  private readonly serverCopy = signal<UserUiPreferences | null>(null);
  private readonly saves = new Subject<UserUiPreferences>();
  private started = false;

  /** Idempotent: the shell calls it once per app; a second call is a no-op. */
  start(): void {
    if (this.started) return;
    this.started = true;

    this.saves
      .pipe(
        debounceTime(USER_PREFERENCES_SAVE_DEBOUNCE_MS),
        distinctUntilChanged((a, b) => a.theme === b.theme && a.density === b.density),
        switchMap((preferences) =>
          this.apiClient.put<UserUiPreferences>(USER_PREFERENCES_PATH, preferences).pipe(catchError(() => EMPTY)),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((saved) => this.serverCopy.set(normalise(saved)));

    // A user arriving (or changing) pulls their copy; leaving forgets the server copy so nothing is
    // written on behalf of the next person before theirs has loaded.
    effect(() => {
      const user = this.authService.currentUser();
      untracked(() => {
        this.serverCopy.set(null);
        if (user) this.load();
      });
    }, { injector: this.injector });

    // Every change after the server copy arrived goes back to it.
    effect(() => {
      const current: UserUiPreferences = { theme: this.theme.preference(), density: this.density.density() };
      const known = this.serverCopy();
      if (known && (known.theme !== current.theme || known.density !== current.density)) {
        this.saves.next(current);
      }
    }, { injector: this.injector });
  }

  private load(): void {
    this.apiClient
      .get<UserUiPreferences>(USER_PREFERENCES_PATH)
      .pipe(catchError(() => EMPTY), takeUntilDestroyed(this.destroyRef))
      .subscribe((preferences) => {
        const loaded = normalise(preferences);
        this.serverCopy.set(loaded);
        this.theme.setPreference(loaded.theme);
        this.density.setDensity(loaded.density);
      });
  }
}

function normalise(value: Partial<UserUiPreferences> | null | undefined): UserUiPreferences {
  return {
    theme: isThemePreference(value?.theme) ? value.theme : 'system',
    density: isAppDensity(value?.density) ? value.density : 'comfortable',
  };
}
