import { firstValueFrom } from 'rxjs';
import type { DraftRecord } from '../../../contracts/draft';
import { createInMemoryDraftStorage } from './in-memory-draft-storage';

function record(userId: string, value: Record<string, unknown> = {}): DraftRecord {
  return {
    identity: { userId, formId: 'contact', mode: 'create', recordId: null },
    formVersion: 'v1',
    value,
    savedAt: new Date().toISOString(),
    baseVersion: null,
  };
}

describe('createInMemoryDraftStorage', () => {
  it('returns null for a draft that was never saved', async () => {
    const storage = createInMemoryDraftStorage();
    expect(await firstValueFrom(storage.load('missing'))).toBeNull();
  });

  it('saves and loads a draft back by id', async () => {
    const storage = createInMemoryDraftStorage();
    const saved = record('u1', { name: 'Alice' });

    await firstValueFrom(storage.save('draft-1', saved));

    expect(await firstValueFrom(storage.load('draft-1'))).toEqual(saved);
  });

  it('deletes a draft', async () => {
    const storage = createInMemoryDraftStorage();
    await firstValueFrom(storage.save('draft-1', record('u1')));
    await firstValueFrom(storage.delete('draft-1'));

    expect(await firstValueFrom(storage.load('draft-1'))).toBeNull();
  });

  it('lists only the drafts belonging to the given user', async () => {
    const storage = createInMemoryDraftStorage();
    await firstValueFrom(storage.save('d1', record('u1')));
    await firstValueFrom(storage.save('d2', record('u2')));
    await firstValueFrom(storage.save('d3', record('u1')));

    const u1Drafts = await firstValueFrom(storage.listByUser('u1'));
    expect(u1Drafts).toHaveLength(2);
  });
});
