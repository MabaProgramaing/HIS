import { Injectable, effect, signal } from '@angular/core';

export type AppDirection = 'ltr' | 'rtl';

const STORAGE_KEY = 'gl-direction';
const LANG_BY_DIRECTION: Record<AppDirection, string> = {
  ltr: 'en',
  rtl: 'ar',
};

/**
 * App-shell-level text direction. Persists the chosen direction to localStorage and applies it
 * to the document root (`dir` + `lang`) so every page -- including PrimeNG components, which
 * mirror off the nearest `[dir="rtl"]` ancestor rather than a config flag -- flips together.
 *
 * This governs overall app layout direction only. Individual bilingual-content fields (e.g. an
 * Arabic name input) keep their own always-RTL rendering via the `.gl-rtl-field` CSS class,
 * independent of this app-wide toggle.
 */
@Injectable({ providedIn: 'root' })
export class DirectionService {
  private readonly _direction = signal<AppDirection>(readStoredDirection());
  readonly direction = this._direction.asReadonly();

  constructor() {
    effect(() => {
      const direction = this._direction();
      document.documentElement.setAttribute('dir', direction);
      document.documentElement.setAttribute('lang', LANG_BY_DIRECTION[direction]);
      try {
        localStorage.setItem(STORAGE_KEY, direction);
      } catch {
        // localStorage unavailable (e.g. private browsing) -- direction still applies for this session.
      }
    });
  }

  setDirection(direction: AppDirection): void {
    this._direction.set(direction);
  }

  toggle(): void {
    this._direction.set(this._direction() === 'ltr' ? 'rtl' : 'ltr');
  }
}

function readStoredDirection(): AppDirection {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    return stored === 'rtl' ? 'rtl' : 'ltr';
  } catch {
    return 'ltr';
  }
}
