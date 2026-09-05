import { Injectable, effect, signal } from '@angular/core';

export type AppTheme = 'light' | 'dark';

const STORAGE_KEY = 'gl-theme';

/**
 * App-shell-level color theme. Persists the chosen theme to localStorage and applies it to the
 * document root via `data-theme`, the attribute `tokens.scss` and PrimeNG's `darkModeSelector`
 * are already keyed on -- so flipping this is the only wiring needed for both the design-system
 * tokens and PrimeNG's own dark variants to switch together.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly _theme = signal<AppTheme>(readStoredTheme());
  readonly theme = this._theme.asReadonly();

  constructor() {
    effect(() => {
      const theme = this._theme();
      document.documentElement.setAttribute('data-theme', theme);
      try {
        localStorage.setItem(STORAGE_KEY, theme);
      } catch {
        // localStorage unavailable (e.g. private browsing) -- theme still applies for this session.
      }
    });
  }

  setTheme(theme: AppTheme): void {
    this._theme.set(theme);
  }

  toggle(): void {
    this._theme.set(this._theme() === 'light' ? 'dark' : 'light');
  }
}

function readStoredTheme(): AppTheme {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    return stored === 'dark' ? 'dark' : 'light';
  } catch {
    return 'light';
  }
}
