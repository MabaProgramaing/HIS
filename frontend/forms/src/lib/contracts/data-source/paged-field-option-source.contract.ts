import type { Observable } from 'rxjs';
import type { FieldOption, FieldOptionSource } from './field-option-source.contract';

export interface FieldOptionPage {
  readonly options: readonly FieldOption[];
  /** Opaque to the field -- pass it back as `cursor` to fetch the next page. `null` means there is no next page. */
  readonly nextCursor: string | null;
}

/**
 * A `FieldOptionSource` whose result set is too large to search in one page -- lazy-loading more
 * results as the user scrolls, rather than one unbounded `search()` call (architecture §7.3/§8:
 * "server-side pagination ... lazy load"). `searchPage(query, null)` fetches the first page.
 *
 * Deliberately a separate, additive contract rather than a change to `FieldOptionSource` --
 * `autocomplete-field` doesn't consume this yet (that's a field-level change -- wiring PrimeNG's
 * own virtual-scroll/lazy-load support into the field -- for whenever a real paginated-list field
 * is actually needed); this contract exists so a host's own paginated API can be modelled now
 * without waiting on that.
 */
export interface PagedFieldOptionSource extends FieldOptionSource {
  searchPage(query: string, cursor: string | null): Observable<FieldOptionPage>;
}
