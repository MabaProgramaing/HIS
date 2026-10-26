import type { DraftRecord } from '../../../contracts/draft';

/**
 * The record this draft is based on may have changed on the server since (architecture §7.7:
 * "record edits may change remotely while drafts exist; detect and resolve data conflicts rather
 * than blindly applying an older draft"). `null` `currentServerVersion` (a brand-new Create record
 * that was never versioned) never conflicts -- there's nothing to have diverged from yet.
 */
export function hasDraftConflict(draft: DraftRecord, currentServerVersion: string | null): boolean {
  if (draft.baseVersion === null || currentServerVersion === null) {
    return false;
  }

  return draft.baseVersion !== currentServerVersion;
}
