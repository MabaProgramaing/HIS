import type { DraftIdentity } from '../../../contracts/draft';
import { buildDraftId } from './build-draft-id';

describe('buildDraftId', () => {
  it('produces the same id for the same identity', () => {
    const identity: DraftIdentity = { userId: 'u1', formId: 'contact', mode: 'edit', recordId: 'r1' };
    expect(buildDraftId(identity)).toBe(buildDraftId({ ...identity }));
  });

  it('produces different ids for different users/forms/modes/records', () => {
    const base: DraftIdentity = { userId: 'u1', formId: 'contact', mode: 'edit', recordId: 'r1' };
    const ids = new Set([
      buildDraftId(base),
      buildDraftId({ ...base, userId: 'u2' }),
      buildDraftId({ ...base, formId: 'other' }),
      buildDraftId({ ...base, mode: 'view' }),
      buildDraftId({ ...base, recordId: 'r2' }),
    ]);

    expect(ids.size).toBe(5);
  });

  it('distinguishes two Create drafts of the same form via instanceKey', () => {
    const base: DraftIdentity = { userId: 'u1', formId: 'contact', mode: 'create', recordId: null };
    expect(buildDraftId({ ...base, instanceKey: 'tab-1' })).not.toBe(buildDraftId({ ...base, instanceKey: 'tab-2' }));
  });
});
