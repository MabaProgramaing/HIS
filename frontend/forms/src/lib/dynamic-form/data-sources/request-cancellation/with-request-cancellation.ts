import { filter } from 'rxjs/operators';
import type { FieldOptionSource } from '../../../contracts/data-source';

/**
 * Wraps a `search` so a newer query always wins over a still-in-flight older one, even if the
 * older request resolves later (a slow network response landing after a faster, newer one --
 * architecture §7.3's "cancel/ignore obsolete requests", risk register: "stale server response
 * changes current options"). Each call captures a generation number; if a NEWER call has started
 * by the time an OLDER one's result arrives, that result is silently dropped instead of
 * overwriting the newer one. `resolveById` passes through unchanged -- a single id lookup has no
 * "superseded by a newer one" race to guard against the way free-text search does.
 */
export function withRequestCancellation(source: FieldOptionSource): FieldOptionSource {
  let latestGeneration = 0;

  return {
    search: (query: string) => {
      const generation = ++latestGeneration;

      return source.search(query).pipe(filter(() => generation === latestGeneration));
    },
    resolveById: (id: string) => source.resolveById(id),
  };
}
