import * as fs from 'fs';
import * as path from 'path';
import { EmrWhenPipe, localClock, localDateTime as isolated, localDay, toLocalInput } from './local-time';

/** The display string without its invisible left-to-right isolate. */
const localDateTime = (instant: string | null) => isolated(instant).replace(/[\u2066\u2069]/g, '');

/** Specs run in Asia/Hebron (jest.config.cts): UTC+3 in October, UTC+2 in January. */
describe('ward-local time', () => {
  it('shows a UTC instant on the ward clock, across the daylight-saving change', () => {
    expect(localDateTime('2026-10-09T09:00:00+00:00')).toBe('2026-10-09 12:00');
    expect(localDateTime('2026-01-15T09:00:00Z')).toBe('2026-01-15 11:00');
    expect(localClock('2026-10-09T09:05:00Z')).toBe('12:05');
  });

  it('puts a late-evening UTC instant on the next local day', () => {
    expect(localDay('2026-10-09T22:30:00Z')).toBe('2026-10-10');
    expect(new EmrWhenPipe().transform('2026-10-09T22:30:00Z', 'date')).toBe('2026-10-10');
  });

  it('never shifts a calendar date (date of birth, start date) through a time zone', () => {
    expect(localDay('1994-03-12')).toBe('1994-03-12');
  });

  it('leaves a value without an offset as the local time it already is', () => {
    expect(localDateTime('2026-10-09T09:00:00')).toBe('2026-10-09 09:00');
  });

  it('fills a datetime-local input with the local clock, not UTC', () => {
    expect(toLocalInput(new Date('2026-10-09T09:00:00Z'))).toBe('2026-10-09T12:00');
  });

  it('keeps date and time in reading order inside Arabic text', () => {
    expect(isolated('2026-10-09T09:00:00Z')).toBe('\u20662026-10-09 12:00\u2069');
  });

  it('renders nothing for no value', () => {
    const pipe = new EmrWhenPipe();
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined, 'time')).toBe('');
    expect(pipe.transform('2026-10-09T09:00:00Z', 'time')).toBe('12:00');
  });
});

/**
 * Cutting the time or the day out of an API instant shows UTC (three hours off on the ward, and yesterday's
 * date after local midnight). Every such cut in the EMR was replaced by `emrWhen` / `localDateTime` /
 * `localDay`; this keeps a new screen from bringing it back.
 */
describe('no UTC clock cut out of an instant', () => {
  const appDir = path.join(__dirname, '..');
  const forbidden = [
    /\|\s*slice:\s*0\s*:\s*16/,
    /\|\s*slice:\s*11\s*:\s*16/,
    /\.slice\(0,\s*16\)/,
    /\.slice\(11,\s*16\)/,
    // The day of an instant (`recordedAt`, `admittedAt`, ...) is the UTC day when cut from the string: wrong from
    // local midnight to 02:00/03:00. `plannedDischargeAt` is the exception -- a chosen day stored as UTC midnight.
    /\b(?!plannedDischargeAt\b)\w+At\s*\|\s*slice:\s*0\s*:\s*10/,
    /\b(?!plannedDischargeAt\b)\w+At(\(\))?!?\.(slice|substring)\(0,\s*10\)/,
  ];

  function sources(dir: string): string[] {
    return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) {
        return sources(full);
      }
      return entry.name.endsWith('.ts') && !entry.name.endsWith('.spec.ts') && entry.name !== 'local-time.ts' ? [full] : [];
    });
  }

  it('finds none', () => {
    const offenders = sources(appDir).flatMap((file) =>
      fs
        .readFileSync(file, 'utf-8')
        .split('\n')
        .map((line, index) => ({ line, index }))
        .filter(({ line }) => forbidden.some((pattern) => pattern.test(line)))
        .map(({ index }) => `${path.relative(appDir, file)}:${index + 1}`),
    );

    expect(offenders).toEqual([]);
  });
});
