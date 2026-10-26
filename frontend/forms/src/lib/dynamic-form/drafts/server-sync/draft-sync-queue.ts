import { type Subscription, firstValueFrom } from 'rxjs';
import type { DraftRecord, DraftSyncTransport } from '../../../contracts/draft';
import { onConnectivityChange } from './connectivity';

export interface DraftSyncQueue {
  /** Pushes now if online, otherwise holds it for the next `online` transition -- never dropped. */
  enqueue(record: DraftRecord): void;
  readonly pending: readonly DraftRecord[];
  dispose(): void;
}

/**
 * Queues a draft push while offline and drains the queue (in order, oldest first) the moment
 * connectivity returns (architecture §7.7: "sync must handle offline/online transitions ...
 * retries"). A push that fails once connectivity IS back is re-queued at the front for the next
 * attempt rather than dropped -- no exponential backoff/retry-limit yet, deliberately simple
 * until a real app's actual failure modes justify more.
 */
export function createDraftSyncQueue(transport: DraftSyncTransport): DraftSyncQueue {
  let queue: DraftRecord[] = [];
  let draining = false;

  async function drain(): Promise<void> {
    if (draining) {
      return;
    }

    draining = true;

    while (queue.length > 0 && isOnlineNow()) {
      const [next, ...rest] = queue;
      queue = rest;

      try {
        await firstValueFrom(transport.push(next));
      } catch {
        queue = [next, ...queue];
        break;
      }
    }

    draining = false;
  }

  function isOnlineNow(): boolean {
    return typeof navigator === 'undefined' || navigator.onLine;
  }

  const subscription: Subscription = onConnectivityChange().subscribe((online) => {
    if (online) {
      void drain();
    }
  });

  return {
    enqueue: (record) => {
      queue.push(record);
      void drain();
    },
    get pending() {
      return queue;
    },
    dispose: () => subscription.unsubscribe(),
  };
}
