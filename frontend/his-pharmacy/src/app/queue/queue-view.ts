/**
 * Which face of the queue this person last chose -- the table or the board (HIS-062). A per-browser
 * convenience, so it lives in localStorage and every read is guarded: a private window or blocked
 * storage simply means the default, never an error.
 */
export type QueueView = 'table' | 'board';

const STORAGE_KEY = 'his-pharmacy.queue.view';

export function readQueueView(): QueueView {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'board' ? 'board' : 'table';
  } catch {
    return 'table';
  }
}

export function writeQueueView(view: QueueView): void {
  try {
    localStorage.setItem(STORAGE_KEY, view);
  } catch {
    // Storage unavailable: the choice lasts for this page only.
  }
}

/** The route for a view, so the toggle on either page cannot drift from the other. */
export function queueViewRoute(view: QueueView): string {
  return view === 'board' ? '/queue/board' : '/queue';
}
