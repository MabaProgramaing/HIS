import { of } from 'rxjs';
import type { DraftRecord, DraftStorage } from '../../../contracts/draft';

/**
 * A plain in-memory `DraftStorage` -- the reference implementation this phase's own tests run
 * against, and a reasonable default for a server-rendered/test environment with no browser
 * storage at all. A real app persists across reloads with `createIndexedDbDraftStorage` instead
 * (same contract, swap one for the other); this one does NOT survive a page reload, by design.
 */
export function createInMemoryDraftStorage(): DraftStorage {
  const records = new Map<string, DraftRecord>();

  return {
    save: (draftId, record) => {
      records.set(draftId, record);
      return of(undefined);
    },
    load: (draftId) => of(records.get(draftId) ?? null),
    delete: (draftId) => {
      records.delete(draftId);
      return of(undefined);
    },
    listByUser: (userId) => of(Array.from(records.values()).filter((record) => record.identity.userId === userId)),
  };
}
