import { firstValueFrom } from 'rxjs';
import type { DraftIdentity, DraftRecord } from '../../../contracts/draft';
import { buildDraftId } from '../draft-identity';
import { createInMemoryDraftStorage } from '../local-persistence';
import { isDraftExpired, pruneExpiredDrafts } from './prune-expired-drafts';

function identity(recordId: string): DraftIdentity {
  return { userId: 'u1', formId: 'f', mode: 'edit', recordId };
}

function record(savedAt: string, recordId: string): DraftRecord {
  return { identity: identity(recordId), formVersion: 'v1', value: {}, savedAt, baseVersion: null };
}

describe('isDraftExpired', () => {
  it('is false for a draft saved within the max age', () => {
    const now = new Date('2026-01-02T00:00:00Z');
    expect(isDraftExpired(record('2026-01-01T23:00:00Z', 'r1'), 24 * 60 * 60 * 1000, now)).toBe(false);
  });

  it('is true for a draft older than the max age', () => {
    const now = new Date('2026-01-10T00:00:00Z');
    expect(isDraftExpired(record('2026-01-01T00:00:00Z', 'r1'), 24 * 60 * 60 * 1000, now)).toBe(true);
  });
});

describe('pruneExpiredDrafts', () => {
  it('deletes only the expired drafts for that user, reporting how many', async () => {
    const storage = createInMemoryDraftStorage();
    const now = new Date('2026-01-10T00:00:00Z');
    const old = record('2026-01-01T00:00:00Z', 'old-record');
    const recent = record('2026-01-09T12:00:00Z', 'recent-record');

    await firstValueFrom(storage.save(buildDraftId(old.identity), old));
    await firstValueFrom(storage.save(buildDraftId(recent.identity), recent));

    const pruned = await firstValueFrom(pruneExpiredDrafts(storage, 'u1', 24 * 60 * 60 * 1000, now));

    expect(pruned).toBe(1);
    expect(await firstValueFrom(storage.load(buildDraftId(old.identity)))).toBeNull();
    expect(await firstValueFrom(storage.load(buildDraftId(recent.identity)))).not.toBeNull();
  });

  it('reports 0 and deletes nothing when there is nothing expired', async () => {
    const storage = createInMemoryDraftStorage();
    const now = new Date('2026-01-01T00:00:30Z');
    const fresh = record('2026-01-01T00:00:00Z', 'fresh-record');
    await firstValueFrom(storage.save(buildDraftId(fresh.identity), fresh));

    const pruned = await firstValueFrom(pruneExpiredDrafts(storage, 'u1', 24 * 60 * 60 * 1000, now));

    expect(pruned).toBe(0);
    expect(await firstValueFrom(storage.load(buildDraftId(fresh.identity)))).not.toBeNull();
  });
});
