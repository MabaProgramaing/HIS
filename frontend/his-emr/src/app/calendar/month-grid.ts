/**
 * Month-grid arithmetic for the follow-up calendar, on plain `yyyy-MM-dd` strings in UTC so a day never
 * shifts with the browser's time zone (a follow-up is due on a date, not at an instant).
 */

export interface MonthGrid {
  /** First visible day (start of the week that holds the 1st). */
  from: string;
  /** Last visible day; six full weeks after `from`, so the grid never changes height between months. */
  to: string;
  /** 42 days, row by row. */
  days: readonly GridDay[];
}

export interface GridDay {
  date: string;
  dayOfMonth: number;
  inMonth: boolean;
}

/** Saturday: the first day of the working week in Palestine and much of the region. */
export const WEEK_START = 6;

export function toIsoDate(date: Date): string {
  return date.toISOString().slice(0, 10);
}

/** `year`/`month` (0-based) of the month to show. */
export function buildMonthGrid(year: number, month: number, weekStart = WEEK_START): MonthGrid {
  const first = new Date(Date.UTC(year, month, 1));
  const offset = (first.getUTCDay() - weekStart + 7) % 7;
  const start = new Date(Date.UTC(year, month, 1 - offset));

  const days: GridDay[] = [];
  for (let i = 0; i < 42; i++) {
    const day = new Date(start.getTime() + i * 86_400_000);
    days.push({ date: toIsoDate(day), dayOfMonth: day.getUTCDate(), inMonth: day.getUTCMonth() === month });
  }

  return { from: days[0].date, to: days[days.length - 1].date, days };
}

/** The seven weekday indexes (0 = Sunday) in display order. */
export function weekdayOrder(weekStart = WEEK_START): number[] {
  return Array.from({ length: 7 }, (_, i) => (weekStart + i) % 7);
}
