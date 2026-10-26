import type { Observable } from 'rxjs';
import type { DraftRecord } from './draft-record.contract';

/**
 * A replaceable local persistence adapter -- IndexedDB is the initial candidate (architecture
 * §7.7), but nothing here is IndexedDB-specific. `draftId` is the caller's stable key (build it
 * with `buildDraftId`), not re-derived here, so storage stays a dumb key/value layer.
 */
export interface DraftStorage {
  save(draftId: string, record: DraftRecord): Observable<void>;
  load(draftId: string): Observable<DraftRecord | null>;
  delete(draftId: string): Observable<void>;
  /** For retention/expiry sweeps and "list my other unsaved work" -- every draft belonging to one user/tenant. */
  listByUser(userId: string): Observable<readonly DraftRecord[]>;
}
