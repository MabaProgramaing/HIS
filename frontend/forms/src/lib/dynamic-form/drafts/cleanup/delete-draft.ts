import type { Observable } from 'rxjs';
import type { DraftIdentity, DraftStorage } from '../../../contracts/draft';
import { buildDraftId } from '../draft-identity';

/**
 * Only call this on confirmed successful authoritative submission, explicit discard, or expiry
 * under retention policy (architecture §7.7) -- never speculatively, or a late-arriving sync
 * write can recreate a draft the user thought they'd discarded.
 */
export function deleteDraft(storage: DraftStorage, identity: DraftIdentity): Observable<void> {
  return storage.delete(buildDraftId(identity));
}
