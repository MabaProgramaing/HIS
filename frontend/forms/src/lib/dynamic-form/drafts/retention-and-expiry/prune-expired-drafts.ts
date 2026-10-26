import { type Observable, forkJoin, map, of, switchMap } from 'rxjs';
import type { DraftRecord, DraftStorage } from '../../../contracts/draft';
import { buildDraftId } from '../draft-identity';

export function isDraftExpired(record: DraftRecord, maxAgeMs: number, now: Date = new Date()): boolean {
  return now.getTime() - new Date(record.savedAt).getTime() > maxAgeMs;
}

/** Deletes every draft of `userId`'s older than `maxAgeMs` -- a periodic sweep, not something run on every open (architecture §7.7's "retention limits"). Returns how many were pruned. */
export function pruneExpiredDrafts(storage: DraftStorage, userId: string, maxAgeMs: number, now: Date = new Date()): Observable<number> {
  return storage.listByUser(userId).pipe(
    switchMap((records) => {
      const expired = records.filter((record) => isDraftExpired(record, maxAgeMs, now));

      if (expired.length === 0) {
        return of(0);
      }

      return forkJoin(expired.map((record) => storage.delete(buildDraftId(record.identity)))).pipe(map(() => expired.length));
    }),
  );
}
