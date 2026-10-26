import { of, throwError } from 'rxjs';
import type { DraftRecord, DraftSyncTransport } from '../../../contracts/draft';
import { createDraftSyncQueue } from './draft-sync-queue';

function record(recordId: string): DraftRecord {
  return { identity: { userId: 'u1', formId: 'f', mode: 'edit', recordId }, formVersion: 'v1', value: {}, savedAt: new Date().toISOString(), baseVersion: null };
}

describe('createDraftSyncQueue', () => {
  it('pushes immediately while online, leaving nothing pending', async () => {
    const pushed: DraftRecord[] = [];
    const transport: DraftSyncTransport = { push: (r) => { pushed.push(r); return of(undefined); }, pull: () => of(null) };
    const queue = createDraftSyncQueue(transport);

    queue.enqueue(record('r1'));
    await Promise.resolve(); // let the async drain loop's microtask settle

    expect(pushed.map((r) => r.identity.recordId)).toEqual(['r1']);
    expect(queue.pending).toEqual([]);

    queue.dispose();
  });

  it('re-queues a record at the front when the push fails, instead of dropping it', async () => {
    const shouldFail = true;
    const transport: DraftSyncTransport = {
      push: () => (shouldFail ? throwError(() => new Error('network down')) : of(undefined)),
      pull: () => of(null),
    };
    const queue = createDraftSyncQueue(transport);

    queue.enqueue(record('r1'));
    await Promise.resolve();

    expect(queue.pending.map((r) => r.identity.recordId)).toEqual(['r1']); // still pending, not dropped

    queue.dispose();
  });
});
