import { queueViewRoute, readQueueView, writeQueueView } from './queue-view';

/** The remembered face of the queue (HIS-062): defaults to the table, survives a round trip, never throws. */
describe('queue-view', () => {
  beforeEach(() => localStorage.clear());

  it('defaults to the table and remembers the board', () => {
    expect(readQueueView()).toBe('table');
    writeQueueView('board');
    expect(readQueueView()).toBe('board');
    expect(queueViewRoute('board')).toBe('/queue/board');
    expect(queueViewRoute('table')).toBe('/queue');
  });

  it('treats anything unexpected in storage as the table', () => {
    localStorage.setItem('his-pharmacy.queue.view', 'kanban');
    expect(readQueueView()).toBe('table');
  });
});
