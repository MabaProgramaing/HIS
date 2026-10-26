import type { DraftRecord } from '../../../contracts/draft';
import { hasDraftConflict } from './detect-draft-conflict';

function draft(baseVersion: string | null): DraftRecord {
  return { identity: { userId: 'u1', formId: 'f', mode: 'edit', recordId: 'r1' }, formVersion: 'v1', value: {}, savedAt: new Date().toISOString(), baseVersion };
}

describe('hasDraftConflict', () => {
  it('is false when the current version matches the draft\'s base version', () => {
    expect(hasDraftConflict(draft('v1'), 'v1')).toBe(false);
  });

  it('is true when the record moved on since the draft was based', () => {
    expect(hasDraftConflict(draft('v1'), 'v2')).toBe(true);
  });

  it('is false for a fresh Create draft with no base version', () => {
    expect(hasDraftConflict(draft(null), 'v1')).toBe(false);
  });

  it('is false when there is no current server version to compare against either', () => {
    expect(hasDraftConflict(draft('v1'), null)).toBe(false);
  });
});
