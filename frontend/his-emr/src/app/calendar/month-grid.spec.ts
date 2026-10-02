import { buildMonthGrid, weekdayOrder } from './month-grid';

describe('buildMonthGrid', () => {
  it('starts on the Saturday on or before the 1st and always shows six weeks', () => {
    // 1 October 2026 is a Thursday, so the grid opens on Saturday 26 September.
    const grid = buildMonthGrid(2026, 9);

    expect(grid.days).toHaveLength(42);
    expect(grid.from).toBe('2026-09-26');
    expect(grid.to).toBe('2026-11-06');
    expect(grid.days[0].inMonth).toBe(false);
    expect(grid.days.find((d) => d.date === '2026-10-01')?.inMonth).toBe(true);
  });

  it('opens on the 1st itself when the month starts on the week start', () => {
    // 1 August 2026 is a Saturday.
    expect(buildMonthGrid(2026, 7).from).toBe('2026-08-01');
  });

  it('crosses the year boundary', () => {
    const grid = buildMonthGrid(2026, 11);

    expect(grid.days.filter((d) => d.inMonth)).toHaveLength(31);
    expect(grid.to.startsWith('2027-01')).toBe(true);
  });

  it('keeps the window inside what the calendar endpoint accepts', () => {
    const grid = buildMonthGrid(2027, 1);
    const span = (Date.parse(grid.to) - Date.parse(grid.from)) / 86_400_000;

    expect(span).toBe(41);
    expect(span).toBeLessThanOrEqual(62);
  });
});

describe('weekdayOrder', () => {
  it('runs Saturday to Friday', () => {
    expect(weekdayOrder()).toEqual([6, 0, 1, 2, 3, 4, 5]);
  });
});
