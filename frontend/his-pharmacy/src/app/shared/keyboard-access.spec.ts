import { readFileSync } from 'node:fs';
import { join } from 'node:path';

/**
 * The keyboard guard over the ten pages this task covers (HIS-130).
 *
 * <p>
 * <b>The ten, named here because "the ten main pages" cannot be verified by a reader.</b> The app has
 * thirty-five feature folders. These are the three the task's Goal names -- the queue board,
 * verification (the order review) and dispensing -- plus the seven a pharmacist touches most in a
 * shift. The same list is in the LOG.
 * </p>
 *
 * <p>
 * <b>Why a source guard rather than rendering each page.</b> The repo already uses this shape for
 * <code>design-tokens.spec.ts</code>, and it buys the thing that matters here: it cannot be
 * satisfied by a page being absent from a test bed. Rendering ten pages would mean stubbing dozens
 * of services, and a stub that fails to construct silently skips the assertion. This reads what
 * ships.
 * </p>
 *
 * <p>
 * <b>What it does not claim.</b> It cannot tell whether a focus order is sensible, only whether
 * something has been done that makes it unknowable -- a positive <code>tabindex</code>. It cannot
 * judge whether a label reads well, only whether an icon-only control has one at all. Those are the
 * two defects that make a page unusable by keyboard, and they are both decidable from the source.
 * </p>
 */
const APP = join(__dirname, '..');

/** The ten. Change this list only with the LOG entry that says why. */
const PAGES: readonly { name: string; file: string }[] = [
  { name: 'Queue board', file: 'queue/queue-board.page.ts' },
  { name: 'Verification (order review)', file: 'queue/order-review.page.ts' },
  { name: 'Dispensing (labels)', file: 'queue/dispense-labels.page.ts' },
  { name: 'Doses', file: 'doses/doses.page.ts' },
  { name: 'Dose safety (parameter policies)', file: 'dose-safety/parameter-policies.page.ts' },
  { name: 'Outpatient', file: 'outpatient/outpatient.page.ts' },
  { name: 'Pickup', file: 'pickup/pickup.page.ts' },
  { name: 'Controlled', file: 'controlled/controlled.page.ts' },
  { name: 'Compounding', file: 'compounding/compounding.page.ts' },
  { name: 'Patient profile', file: 'patient-profile/patient-profile.page.ts' },
];

function read(file: string): string {
  return readFileSync(join(APP, file), 'utf8');
}

describe('keyboard access on the ten covered pages (HIS-130)', () => {
  it('every one of the ten exists, so the list cannot rot into a guard over nothing', () => {
    // A renamed page would otherwise make this whole suite pass by checking no files at all.
    const missing = PAGES.filter((page) => {
      try {
        read(page.file);
        return false;
      } catch {
        return true;
      }
    });

    expect(missing.map((page) => page.file)).toEqual([]);
  });

  it('declares no positive tabindex, which is what makes a focus order unknowable', () => {
    // A positive tabindex lifts one control out of document order and in front of everything else
    // on the page, including the browser chrome's own order. One is enough to make the rest of the
    // page's order meaningless, which is why this is absolute rather than a count.
    const offenders = PAGES.flatMap(({ name, file }) =>
      read(file)
        .split(/\r?\n/)
        .map((line, index) => ({ line, index }))
        .filter(({ line }) => /tabindex\s*=\s*["']?\s*[1-9]/i.test(line))
        .map(({ index, line }) => `${name} (${file}:${index + 1}): ${line.trim()}`),
    );

    expect(offenders).toEqual([]);
  });

  it('puts no click handler on a plain div or span without making it reachable', () => {
    // A div that responds to click and nothing else is invisible to the keyboard entirely: no tab
    // stop, no Enter, no Space. Either it is a <button>, or it carries a role and a tabindex.
    const offenders = PAGES.flatMap(({ name, file }) =>
      read(file)
        .split(/\r?\n/)
        .map((line, index) => ({ line, index }))
        .filter(({ line }) => /<(div|span|li|td)\b[^>]*\(click\)/.test(line))
        .filter(({ line }) => !/tabindex/i.test(line) || !/role\s*=/i.test(line))
        .map(({ index, line }) => `${name} (${file}:${index + 1}): ${line.trim()}`),
    );

    expect(offenders).toEqual([]);
  });

  it('gives every icon-only button an accessible name', () => {
    // A <p-button> with an icon and no label renders as a button whose entire accessible name is
    // empty: a screen reader reads "button" and the user has to guess. PrimeNG takes ariaLabel;
    // a label or an aria-label attribute both count too.
    const offenders = PAGES.flatMap(({ name, file }) =>
      read(file)
        .split(/\r?\n/)
        .map((line, index) => ({ line, index }))
        .filter(({ line }) => /<p-button\b/.test(line) && /\bicon=/.test(line))
        .filter(({ line }) => !/\[?label\]?=/.test(line) && !/ariaLabel/i.test(line) && !/aria-label/i.test(line))
        .map(({ index, line }) => `${name} (${file}:${index + 1}): ${line.trim()}`),
    );

    expect(offenders).toEqual([]);
  });

  it('marks decorative icons aria-hidden, so they are not read as content', () => {
    // A bare <i class="pi pi-..."> next to a label is announced as an unnamed graphic between the
    // words. Every one of these is decoration; the text beside it is the content.
    const offenders = PAGES.flatMap(({ name, file }) =>
      read(file)
        .split(/\r?\n/)
        .map((line, index) => ({ line, index }))
        .filter(({ line }) => /<i\b[^>]*class=(?:"|')[^"']*\bpi\b/.test(line))
        .filter(({ line }) => !/aria-hidden/i.test(line))
        .map(({ index, line }) => `${name} (${file}:${index + 1}): ${line.trim()}`),
    );

    expect(offenders).toEqual([]);
  });
});
