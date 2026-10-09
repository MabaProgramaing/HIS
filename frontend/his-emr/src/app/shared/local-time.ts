import { Pipe, PipeTransform } from '@angular/core';

/**
 * Clinical times on screen are ward-local. The API sends instants in UTC (`2026-10-09T09:00:00+00:00`), so
 * cutting the string -- `value.slice(0, 16)`, `value | slice: 0 : 16` -- shows the UTC clock: in Palestine
 * (UTC+2/+3) a dose given at 12:00 reads 09:00. Every instant is formatted through these instead. A value
 * without an offset is read as local already and comes back unchanged.
 */

const pad = (n: number) => `${n}`.padStart(2, '0');

/** A datetime-local input value (`yyyy-MM-ddTHH:mm`) for an instant, in the viewer's zone. */
export function toLocalInput(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

/**
 * `yyyy-MM-dd HH:mm` in the viewer's zone, for display; empty for no value. Wrapped in a left-to-right
 * isolate (U+2066 ... U+2069, invisible): in Arabic the space between date and time would otherwise let the
 * bidi algorithm show "12:00 2026-10-09".
 */
export function localDateTime(instant: string | null | undefined): string {
  return instant ? `\u2066${toLocalInput(new Date(instant)).replace('T', ' ')}\u2069` : '';
}

/** `HH:mm` in the viewer's zone; empty for no value. */
export function localClock(instant: string | null | undefined): string {
  return instant ? toLocalInput(new Date(instant)).slice(11) : '';
}

/**
 * `yyyy-MM-dd` of an instant in the viewer's zone; empty for no value. A calendar date (`2026-10-09`, no time
 * part) is already a day and comes back unchanged -- it is never shifted through a time zone.
 */
export function localDay(instant: string | null | undefined): string {
  if (!instant) {
    return '';
  }
  return DATE_ONLY.test(instant) ? instant : toLocalInput(new Date(instant)).slice(0, 10);
}

const DATE_ONLY = /^\d{4}-\d{2}-\d{2}$/;

/**
 * Template form: `{{ at | emrWhen }}` for date and time, `{{ at | emrWhen: 'time' }}` for the clock only,
 * `{{ at | emrWhen: 'date' }}` for the local day.
 */
@Pipe({ name: 'emrWhen' })
export class EmrWhenPipe implements PipeTransform {
  transform(instant: string | null | undefined, part: 'datetime' | 'time' | 'date' = 'datetime'): string {
    switch (part) {
      case 'time':
        return localClock(instant);
      case 'date':
        return localDay(instant);
      default:
        return localDateTime(instant);
    }
  }
}
