import type { Observable } from 'rxjs';

/** A resolved, displayable option -- the minimal shape `autocomplete-field` renders and emits by id. */
export interface FieldOption {
  readonly id: string;
  readonly label: string;
}

/**
 * The minimal shape a standalone field needs to fetch its own options: "give me matches for this
 * query" and "resolve this id back to its option" (the latter so an edit screen or a restored
 * draft can show the right label for a value it only has the id of -- architecture §7.1).
 * Request-cancellation (`withRequestCancellation`) and paging (`PagedFieldOptionSource` below)
 * build on top of this same contract rather than replacing it.
 */
export interface FieldOptionSource {
  search(query: string): Observable<readonly FieldOption[]>;
  resolveById(id: string): Observable<FieldOption | null>;
}
