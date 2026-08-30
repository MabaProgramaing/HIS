import { Injectable, effect, signal } from '@angular/core';

export type TableDensity = 'comfortable' | 'compact';

const STORAGE_KEY = 'gl-inventory-density';

function readStoredDensity(): TableDensity {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'compact' ? 'compact' : 'comfortable';
  } catch {
    // localStorage unavailable (private browsing, locked-down kiosk) -- fall back to the default.
    return 'comfortable';
  }
}

/**
 * How tightly table rows are packed, remembered per user.
 *
 * Written as a document attribute rather than a class on each table, because the padding lives in
 * a token pair (`--gl-table-cell-padding-*`) that `[data-density='compact']` re-declares. One
 * attribute on `<html>` therefore re-rows every one of the ~91 tables in the module at once --
 * threading a class through 60 files to achieve the same thing would guarantee stragglers.
 *
 * Deliberately mirrors DirectionService: same signal-plus-effect shape, same localStorage
 * behaviour including the swallowed write, so there is one idiom for "a preference that outlives
 * the session" rather than two.
 */
@Injectable({ providedIn: 'root' })
export class DensityService {
  private readonly _density = signal<TableDensity>(readStoredDensity());
  readonly density = this._density.asReadonly();

  constructor() {
    effect(() => {
      const density = this._density();
      document.documentElement.setAttribute('data-density', density);

      try {
        localStorage.setItem(STORAGE_KEY, density);
      } catch {
        // Preference still applies for this session; it just will not survive a reload.
      }
    });
  }

  setDensity(density: TableDensity): void {
    this._density.set(density);
  }

  toggle(): void {
    this._density.set(this._density() === 'compact' ? 'comfortable' : 'compact');
  }
}
