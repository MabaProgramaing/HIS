import type { Observable } from 'rxjs';

/** A resolved, displayable option -- the minimal shape `autocomplete-field` renders and emits by id. */
export interface FieldOption {
  readonly id: string;
  readonly label: string;
}

/**
 * The minimal shape a standalone field needs to fetch its own options. This is NOT the full Phase 3
 * dynamic-form data-source contract (pagination/lazy-loading/debounced-search/request-cancellation
 * live under `dynamic-form/data-sources` once the engine exists, per architecture decision #8). A
 * standalone field only ever needs "give me matches for this query" and "resolve this id back to
 * its option", the latter so an edit screen or a restored draft can show the right label for a
 * value it only has the id of (architecture §7.1).
 */
export interface FieldOptionSource {
  search(query: string): Observable<readonly FieldOption[]>;
  resolveById(id: string): Observable<FieldOption | null>;
}
