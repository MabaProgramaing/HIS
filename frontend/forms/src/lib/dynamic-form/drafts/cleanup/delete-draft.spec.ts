import { firstValueFrom } from 'rxjs';
import type { DraftIdentity, DraftRecord } from '../../../contracts/draft';
import { buildDraftId } from '../draft-identity';
import { createInMemoryDraftStorage } from '../local-persistence';
import { deleteDraft } from './delete-draft';

describe('deleteDraft', () => {
  it('deletes the draft matching the identity', async () => {
    const storage = createInMemoryDraftStorage();
    const identity: DraftIdentity = { userId: 'u1', formId: 'f', mode: 'create', recordId: null };
    const record: DraftRecord = { identity, formVersion: 'v1', value: { a: 1 }, savedAt: new Date().toISOString(), baseVersion: null };

    await firstValueFrom(storage.save(buildDraftId(identity), record));
    await firstValueFrom(deleteDraft(storage, identity));

    expect(await firstValueFrom(storage.load(buildDraftId(identity)))).toBeNull();
  });
});
