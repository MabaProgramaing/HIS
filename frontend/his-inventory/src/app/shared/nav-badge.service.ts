import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { EMPTY, Subscription, timer } from 'rxjs';
import { catchError, switchMap } from 'rxjs/operators';

/** Mirrors the backend NavCountsDto. Every field is "how much is waiting in this queue". */
export interface NavCounts {
  requisitionsPendingApproval: number;
  departmentRequisitionsPending: number;
  asnsAnnounced: number;
  receiptsAwaitingInspection: number;
  pickListsOpen: number;
  transfersInTransit: number;
  cycleCountsOpen: number;
  recallsActive: number;
  lowStockScopes: number;
  expiringLots: number;
  computedAt: string;
}

export type NavBadgeKey = keyof Omit<NavCounts, 'computedAt'>;

/** How often the sidebar re-asks. The server holds each answer for 30 s, so this costs one query a minute at most. */
export const NAV_BADGE_POLL_MS = 60_000;

/**
 * The counts behind the sidebar badges, from one endpoint, polled once a minute for the life of the
 * app -- not once per page, and not once per session.
 *
 * This replaces InventoryAlertsService, which fetched two full reports (shortages, expiring stock)
 * once at start-up and then never again, so a badge that said 4 at nine o'clock still said 4 at
 * five. The counts are cheap on the server precisely so they can be current.
 */
@Injectable({ providedIn: 'root' })
export class NavBadgeService {
  private readonly apiClient = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  readonly counts = signal<NavCounts | null>(null);

  private polling: Subscription | null = null;

  /** Starts polling on the first call; later calls are no-ops, so every nav instance may call it. */
  ensurePolling(): void {
    if (this.polling) {
      return;
    }

    this.polling = timer(0, NAV_BADGE_POLL_MS)
      .pipe(
        // A failed poll keeps the last good numbers on screen rather than blanking every badge, and
        // must not end the timer: catch inside the switchMap so the next tick still fires.
        switchMap(() => this.apiClient.get<NavCounts>('/inventory/dashboard/nav-counts').pipe(catchError(() => EMPTY))),
      )
      .subscribe((counts) => this.counts.set(counts));

    this.destroyRef.onDestroy(() => this.polling?.unsubscribe());
  }

  /** The badge for one key, or undefined when zero or unknown -- gl-module-nav never renders "0". */
  badge(key: NavBadgeKey): number | undefined {
    const value = this.counts()?.[key];
    return value ? value : undefined;
  }
}
