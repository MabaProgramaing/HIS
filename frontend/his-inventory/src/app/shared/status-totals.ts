import { Signal, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { PaginatedResponse } from '@greenland/his-shared';

/**
 * Real per-status totals for a list page's KPI tiles.
 *
 * Every list KPI in the module used to be a tally of the rows on screen, presented as though it
 * were a total. Under cursor paging that is the page size: "Draft: 20" meant "20 of the 20 rows
 * loaded are drafts", and there was no way to tell that from the number. Now that the API reports a
 * filtered `totalCount`, each tile asks for its own status and reads the count off the response.
 *
 * A status whose count has not arrived reads as `undefined`, never zero. Pages render that as a
 * dash: a confident "0 awaiting approval" that actually means "not asked yet" is the same defect in
 * a smaller font.
 */
export interface StatusTotals<TStatus extends string> {
  /** The counts so far. Absent keys are unknown, not zero. */
  readonly counts: Signal<Partial<Record<TStatus, number>>>;

  /** Fires one count request per status. Call on load and after anything that moves a record. */
  refresh(): void;
}

/**
 * @param statuses the statuses worth a tile
 * @param countFor asks the API for one page filtered to `status`; only the total is read
 */
export function createStatusTotals<TStatus extends string>(
  statuses: readonly TStatus[],
  countFor: (status: TStatus) => Observable<PaginatedResponse<unknown>>,
): StatusTotals<TStatus> {
  const counts = signal<Partial<Record<TStatus, number>>>({});

  return {
    counts: counts.asReadonly(),
    refresh: () => {
      for (const status of statuses) {
        countFor(status).subscribe({
          next: (page) => {
            if (page.totalCount !== undefined) {
              counts.update((current) => ({ ...current, [status]: page.totalCount }));
            }
          },
          // A tile that cannot be counted stays blank. The list has already reported any real
          // problem, and a second failure message for a decoration is noise.
          error: () => undefined,
        });
      }
    },
  };
}
