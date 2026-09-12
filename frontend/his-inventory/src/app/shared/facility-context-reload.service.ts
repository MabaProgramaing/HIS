import { Injectable, effect, inject } from '@angular/core';
import { Router } from '@angular/router';
import { FacilityContextService } from '@greenland/his-shared';

/**
 * Re-enters the current route when the shell's facility changes, so the page on screen re-reads
 * with the new context. Pages load their data on creation and know nothing about the context;
 * rather than teach forty-five of them to listen, the shell throws the current one away and
 * creates it again -- the same thing a hard refresh would do, without losing the app state.
 *
 * `skipLocationChange` on the detour keeps the history clean: the user sees one URL, unchanged.
 */
@Injectable({ providedIn: 'root' })
export class FacilityContextReloadService {
  private readonly router = inject(Router);
  private readonly context = inject(FacilityContextService);

  private lastFacilityId = this.context.facilityId();

  constructor() {
    effect(() => {
      const facilityId = this.context.facilityId();

      if (facilityId === this.lastFacilityId) {
        return;
      }

      this.lastFacilityId = facilityId;
      const url = this.router.url;
      void this.router.navigateByUrl('/', { skipLocationChange: true }).then(() => this.router.navigateByUrl(url));
    });
  }

  /** Called by the shell so the service exists as soon as the first page renders. */
  ensureWatching(): void {
    // Nothing to do: construction registered the effect.
  }
}
