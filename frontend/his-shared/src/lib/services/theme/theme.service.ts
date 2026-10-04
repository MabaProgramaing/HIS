import { DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';

export type AppTheme = 'light' | 'dark';

/** What the person asked for: a fixed theme, or whatever the operating system is set to. */
export type ThemePreference = 'system' | AppTheme;

export const THEME_PREFERENCES: readonly ThemePreference[] = ['system', 'light', 'dark'];

const STORAGE_KEY = 'gl-theme';
const SYSTEM_DARK_QUERY = '(prefers-color-scheme: dark)';

/**
 * App-shell-level color theme (HIS-070). The *preference* is system / light / dark; the *theme*
 * is what that resolves to right now, following the OS when the preference is `system`. The
 * resolved theme is written to the document root as `data-theme`, the attribute `tokens.scss` and
 * PrimeNG's `darkModeSelector` are both keyed on, and as `color-scheme` so native scrollbars and
 * form controls follow too. The preference is kept in localStorage so the first paint after a
 * reload is right; `UserPreferencesService` then reconciles it with the server copy per user.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly _preference = signal<ThemePreference>(readStoredPreference());
  private readonly _systemDark = signal<boolean>(systemPrefersDark());

  readonly preference = this._preference.asReadonly();
  readonly theme = computed<AppTheme>(() => {
    const preference = this._preference();
    return preference === 'system' ? (this._systemDark() ? 'dark' : 'light') : preference;
  });

  constructor() {
    const media = typeof matchMedia === 'function' ? matchMedia(SYSTEM_DARK_QUERY) : null;
    if (media) {
      const onChange = (event: MediaQueryListEvent): void => this._systemDark.set(event.matches);
      media.addEventListener('change', onChange);
      inject(DestroyRef).onDestroy(() => media.removeEventListener('change', onChange));
    }

    effect(() => {
      const theme = this.theme();
      document.documentElement.setAttribute('data-theme', theme);
      document.documentElement.style.colorScheme = theme;
    });

    effect(() => {
      const preference = this._preference();
      try {
        localStorage.setItem(STORAGE_KEY, preference);
      } catch {
        // localStorage unavailable (e.g. private browsing) -- theme still applies for this session.
      }
    });
  }

  setPreference(preference: ThemePreference): void {
    this._preference.set(preference);
  }

  /** A fixed theme; kept for callers that predate the system option. */
  setTheme(theme: AppTheme): void {
    this._preference.set(theme);
  }

  /** The shell's one button walks system → light → dark → system. */
  toggle(): void {
    const index = THEME_PREFERENCES.indexOf(this._preference());
    this._preference.set(THEME_PREFERENCES[(index + 1) % THEME_PREFERENCES.length]);
  }
}

export function isThemePreference(value: unknown): value is ThemePreference {
  return typeof value === 'string' && (THEME_PREFERENCES as readonly string[]).includes(value);
}

function readStoredPreference(): ThemePreference {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    return isThemePreference(stored) ? stored : 'system';
  } catch {
    return 'system';
  }
}

function systemPrefersDark(): boolean {
  return typeof matchMedia === 'function' && matchMedia(SYSTEM_DARK_QUERY).matches;
}
