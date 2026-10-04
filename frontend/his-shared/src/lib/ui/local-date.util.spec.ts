import { localDateKey } from './local-date.util';

describe('localDateKey', () => {
  it('formats the local calendar date with zero padding', () => {
    expect(localDateKey(new Date(2026, 0, 5, 12, 0))).toBe('2026-01-05');
  });

  it('keeps the local date just after local midnight, where toISOString would move to the UTC day', () => {
    const justAfterMidnight = new Date(2026, 9, 5, 0, 30);
    expect(localDateKey(justAfterMidnight)).toBe('2026-10-05');
  });

  it('defaults to now', () => {
    const now = new Date();
    expect(localDateKey()).toBe(localDateKey(now));
  });
});
