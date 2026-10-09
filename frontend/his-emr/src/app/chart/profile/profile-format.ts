import { localDay } from '../../shared/local-time';

/**
 * Date wording for the patient profile. The chart reads in the user's language, so a date is
 * formatted for it rather than shown as the wire's ISO string.
 */
export function profileLocale(lang: string | null | undefined): string {
  return lang === 'ar' ? 'ar' : 'en-GB';
}

/** "12 Mar 1995" -- a calendar date (no time zone shift: DateOnly values are dates, not instants). */
export function formatDay(
  iso: string | null | undefined,
  lang: string | null | undefined,
): string {
  if (!iso) {
    return '';
  }

  const [year, month, day] = localDay(iso).split('-').map(Number);
  return new Intl.DateTimeFormat(profileLocale(lang), {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(Date.UTC(year, month - 1, day)));
}

/** "Monday" -- the weekday a calendar date falls on. */
export function formatWeekday(
  iso: string | null | undefined,
  lang: string | null | undefined,
): string {
  if (!iso) {
    return '';
  }

  const [year, month, day] = localDay(iso).split('-').map(Number);
  return new Intl.DateTimeFormat(profileLocale(lang), {
    weekday: 'long',
    timeZone: 'UTC',
  }).format(new Date(Date.UTC(year, month - 1, day)));
}

/** "AB" from a first and last name. */
export function initialsOf(
  firstName: string | null | undefined,
  lastName: string | null | undefined,
): string {
  return `${(firstName ?? '').charAt(0)}${(lastName ?? '').charAt(0)}`.toUpperCase();
}
