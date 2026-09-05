import { Injectable, computed, effect, signal } from '@angular/core';

export type ThemePreference = 'system' | 'light' | 'dark';

const STORAGE_KEY = 'gl-theme';

function readStoredPreference(): ThemePreference {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    return stored === 'light' || stored === 'dark' ? stored : 'system';
  } catch {
    // localStorage unavailable (private browsing, locked-down kiosk) -- fall back to the default.
    return 'system';
  }
}

function prefersDark(): boolean {
  return typeof matchMedia === 'function' && matchMedia('(prefers-color-scheme: dark)').matches;
}

/**
 * Light or dark, remembered per user.
 *
 * The dark palette already existed and had no way to reach the screen: `tokens.scss` redefines 28
 * tokens under `[data-theme='dark']` -- surfaces, text and all five status triads -- and
 * `provide-greenland-shared.ts` already points PrimeNG's `darkModeSelector` at the same attribute.
 * Nothing anywhere set it, so the whole palette was unreachable. This is the switch.
 *
 * Three states rather than two. "System" is the default and the honest one: someone who has set
 * their OS to dark at 6pm has already expressed the preference, and a two-state toggle forces them
 * to say it again per app. Choosing light or dark explicitly pins it and stops the app following
 * the OS.
 *
 * Deliberately mirrors DensityService: same signal-plus-effect shape, same swallowed localStorage
 * write, so there is one idiom for "a preference that outlives the session" rather than three.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly _preference = signal<ThemePreference>(readStoredPreference());

  /** Tracks the OS setting so that "system" re-resolves when the user changes it mid-session. */
  private readonly _systemPrefersDark = signal(prefersDark());

  readonly preference = this._preference.asReadonly();

  /** What is actually on screen, with "system" resolved. */
  readonly resolved = computed<'light' | 'dark'>(() => {
    const preference = this._preference();

    if (preference === 'system') {
      return this._systemPrefersDark() ? 'dark' : 'light';
    }

    return preference;
  });

  constructor() {
    if (typeof matchMedia === 'function') {
      matchMedia('(prefers-color-scheme: dark)').addEventListener('change', (event) =>
        this._systemPrefersDark.set(event.matches),
      );
    }

    effect(() => {
      // The attribute carries the resolved value, never "system": the stylesheet and PrimeNG both
      // match on [data-theme='dark'] and neither knows how to resolve a preference.
      document.documentElement.setAttribute('data-theme', this.resolved());

      try {
        localStorage.setItem(STORAGE_KEY, this._preference());
      } catch {
        // Preference still applies for this session; it just will not survive a reload.
      }
    });
  }

  setPreference(preference: ThemePreference): void {
    this._preference.set(preference);
  }

  /**
   * Flips to the opposite of what is currently showing.
   *
   * From "system" this pins the explicit opposite rather than cycling through a third state: a
   * person clicking a light/dark control wants the other one, not a tour of the options.
   */
  toggle(): void {
    this._preference.set(this.resolved() === 'dark' ? 'light' : 'dark');
  }
}
