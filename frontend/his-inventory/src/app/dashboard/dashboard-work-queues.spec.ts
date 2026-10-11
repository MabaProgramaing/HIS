import { NavCounts } from '../shared/nav-badge.service';
import { WORK_QUEUES, toWorkQueueRows } from './dashboard-work-queues';

/**
 * The work list exists to answer "what do I do next", so the two things worth pinning are that a
 * line only appears when there is something to do, and that it only appears for somebody who can
 * actually open it. A dashboard offering a row that 403s is worse than one that stays quiet.
 */
describe('dashboard work queues', () => {
  const counts = (overrides: Partial<NavCounts> = {}): NavCounts => ({
    requisitionsPendingApproval: 0,
    departmentRequisitionsPending: 0,
    asnsAnnounced: 0,
    receiptsAwaitingInspection: 0,
    pickListsOpen: 0,
    transfersInTransit: 0,
    cycleCountsOpen: 0,
    recallsActive: 0,
    lowStockScopes: 0,
    expiringLots: 0,
    computedAt: '2026-10-10T00:00:00Z',
    ...overrides,
  });

  /** Translation is the host's job; here the key comes back so the mapping stays visible. */
  const echo = (key: string) => key;
  const everything = () => true;

  it('says nothing before the counts have arrived', () => {
    // Not an empty list of zeroes and not a row of skeletons: until the poll lands there is no
    // claim to make about what is waiting.
    expect(toWorkQueueRows(null, echo, everything)).toEqual([]);
  });

  it('drops a queue with nothing in it', () => {
    const rows = toWorkQueueRows(counts({ pickListsOpen: 2 }), echo, everything);

    expect(rows.map((r) => r.route)).toEqual(['/pick-lists']);
    expect(rows[0].count).toBe(2);
  });

  it('drops a queue the caller may not open', () => {
    const rows = toWorkQueueRows(
      counts({ requisitionsPendingApproval: 4, cycleCountsOpen: 1 }),
      echo,
      (code) => code === 'inventory:cycle-counts:read',
    );

    expect(rows.map((r) => r.route)).toEqual(['/cycle-counts']);
  });

  it('shows nothing at all to someone whose job none of this is', () => {
    const rows = toWorkQueueRows(
      counts({ requisitionsPendingApproval: 4, pickListsOpen: 9, cycleCountsOpen: 1 }),
      echo,
      () => false,
    );

    expect(rows).toEqual([]);
  });

  it('puts what blocks other people first and counting last', () => {
    // Approvals stop somebody else working; a cycle count stops nobody.
    const rows = toWorkQueueRows(
      counts({
        cycleCountsOpen: 1,
        pickListsOpen: 1,
        requisitionsPendingApproval: 1,
        asnsAnnounced: 1,
        departmentRequisitionsPending: 1,
        transfersInTransit: 1,
      }),
      echo,
      everything,
    );

    expect(rows.map((r) => r.route)).toEqual([
      '/requisitions',
      '/department-requisitions',
      '/asns',
      '/stock-transfers',
      '/pick-lists',
      '/cycle-counts',
    ]);
  });

  it('carries the label key through so a missing translation is visible rather than blank', () => {
    const rows = toWorkQueueRows(counts({ asnsAnnounced: 3 }), echo, everything);

    expect(rows[0].label).toBe('dashboard.work.asnsAnnounced');
  });

  it('never shows a count the tiles above already show', () => {
    // expiringLots looks 90 days ahead while the expiring tile uses the overview's 30, and
    // lowStockScopes, recallsActive and receiptsAwaitingInspection each already have a tile. Two
    // different numbers for "expiring" on one screen is worse than one, so these stay off the list
    // -- and this fails if somebody adds one back.
    const rows = toWorkQueueRows(
      counts({ expiringLots: 7, lowStockScopes: 5, recallsActive: 2, receiptsAwaitingInspection: 8 }),
      echo,
      everything,
    );

    expect(rows).toEqual([]);
  });

  it('carries no query parameters, because the count is the list default', () => {
    // NavCounts' own contract is that each count matches what the list shows with its default
    // queue filter -- "a badge of 3 opens onto three rows" -- so narrowing further would be wrong.
    expect(WORK_QUEUES.every((q) => !('queryParams' in q))).toBe(true);
  });

  it('names a permission for every queue', () => {
    expect(WORK_QUEUES.filter((q) => !q.permission)).toEqual([]);
  });
});
