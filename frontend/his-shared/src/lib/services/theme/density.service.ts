import { Injectable, effect, signal } from '@angular/core';

/** Compact is the default; comfortable loosens rows, cards and controls back out. */
export type AppDensity = 'comfortable' | 'compact';

export const APP_DENSITIES: readonly AppDensity[] = ['comfortable', 'compact'];

const STORAGE_KEY = 'gl-density';
/** his-inventory kept its own density under this key before HIS-070; honoured once so nobody's choice is lost. */
const LEGACY_STORAGE_KEY = 'gl-inventory-density';

/**
 * Layout density (HIS-070), applied to the document root as `data-density` -- the attribute
 * `tokens.scss` swaps the table, card, control and rhythm paddings on, and the PrimeNG preset reads
 * the same tokens. Kept in localStorage for the first paint; `UserPreferencesService` reconciles it
 * with the server copy per user.
 *
 * <p>
 * <b>Compact is the default.</b> These are clinical and inventory screens worked all shift by
 * people who want more rows on one screen rather than a roomier page -- a storekeeper triaging a
 * shortage list and a pharmacist verifying a queue both lose to scrolling. The type size does not
 * change with density, so nothing becomes harder to read; only the space around it closes up.
 * Anyone who prefers the looser layout flips it in the shell header and the choice is remembered,
 * and a user who had already chosen comfortable keeps it -- a stored preference outranks this
 * default.
 * </p>
 */
@Injectable({ providedIn: 'root' })
export class DensityService {
  private readonly _density = signal<AppDensity>(readStoredDensity());
  readonly density = this._density.asReadonly();

  constructor() {
    effect(() => {
      const density = this._density();
      document.documentElement.setAttribute('data-density', density);
      try {
        localStorage.setItem(STORAGE_KEY, density);
      } catch {
        // localStorage unavailable -- density still applies for this session.
      }
    });
  }

  setDensity(density: AppDensity): void {
    this._density.set(density);
  }

  toggle(): void {
    this._density.set(this._density() === 'compact' ? 'comfortable' : 'compact');
  }
}

export function isAppDensity(value: unknown): value is AppDensity {
  return typeof value === 'string' && (APP_DENSITIES as readonly string[]).includes(value);
}

function readStoredDensity(): AppDensity {
  try {
    const stored = localStorage.getItem(STORAGE_KEY) ?? localStorage.getItem(LEGACY_STORAGE_KEY);
    return isAppDensity(stored) ? stored : 'compact';
  } catch {
    return 'compact';
  }
}
