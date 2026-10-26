import type { DraftIdentity } from '../../../contracts/draft';

/** A stable string key for storage/lookup -- never parsed back apart, just compared for equality. */
export function buildDraftId(identity: DraftIdentity): string {
  return [identity.userId, identity.formId, identity.mode, identity.recordId ?? 'new', identity.instanceKey ?? ''].join('::');
}
