/**
 * The `yyyy-MM-dd` calendar date of `date` in the viewer's time zone.
 *
 * `date.toISOString().slice(0, 10)` is the UTC date, not the local one: in Palestine (UTC+2/+3)
 * it is yesterday from local midnight until 02:00/03:00. A form defaulting to "today", a report
 * ending "today" or a day view stepping one day forward from local midnight must use this instead.
 */
export function localDateKey(date: Date = new Date()): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}
