import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';

/**
 * The keyboard guard over EVERY page in this app (HIS-130, population derived in HIS-232).
 *
 * <p>
 * <b>What changed and why.</b> HIS-130 shipped this over a hand-written list of ten pages, with the
 * ten named in the source because "the ten main pages" cannot be verified by a reader. That list
 * defended itself against one failure mode and not the other. <b>Entries going stale</b> was covered
 * -- a test asserted every listed file still existed, so the list could not rot into a guard over
 * nothing. <b>Entries never being added</b> was not: a new page was simply never checked and nothing
 * said so. The population went from 35 feature folders at HIS-130, to 64 pages when this was banked,
 * to <b>67 pages across 42 folders</b> when it was measured for this task -- while the list still
 * said ten. Fifty-seven pages were unchecked, and a hand-kept population against a growing app gets
 * worse on its own.
 * </p>
 *
 * <p>
 * <b>So the population is derived and only the EXCLUSIONS are hand-kept.</b> That inverts the failure
 * mode, which is the whole point: before, forgetting to add a page produced <b>silence</b>;
 * now, forgetting to exclude one produces <b>a failing test</b>. A hand-kept list is only safe when
 * the thing it holds is the exception rather than the population.
 * </p>
 *
 * <p>
 * <b>The existence test from HIS-130 is gone, and this is the note that accounts for it.</b> It
 * asserted that every listed page still existed. A derived population <b>cannot name a file that does
 * not exist</b>, so that test could no longer fail for any reason -- it would have been a test that
 * passes by construction, which is worse than no test because it reads like cover.
 * <code>everyExclusionStillNamesARealPage</code> below is its replacement and it guards the one list
 * that is still hand-kept.
 * </p>
 *
 * <p>
 * <b>Why a source guard rather than rendering each page.</b> Unchanged from HIS-130, and it matters
 * more now that the population is sixty-seven: the repo already uses this shape for
 * <code>design-tokens.spec.ts</code>, it cannot be satisfied by a page being absent from a test bed,
 * and rendering would mean stubbing dozens of services per page -- where a stub that fails to
 * construct silently skips the assertion. This reads what ships.
 * </p>
 *
 * <p>
 * <b>What it does not claim.</b> It cannot tell whether a focus order is sensible, only whether
 * something has been done that makes it unknowable -- a positive <code>tabindex</code>. It cannot
 * judge whether a label reads well, only whether an icon-only control has one at all. It is also
 * <b>line-based</b>: a control whose attributes are split across several lines is not seen by these
 * regexes, so a clean run is evidence about single-line declarations and not a proof of accessibility.
 * Those limits are deliberate; each check is decidable from the source or it is not here.
 * </p>
 */
const APP = join(__dirname, '..');

/**
 * Pages exempt from the checks below. <b>Each entry needs one sentence saying why</b>, because an
 * exclusion list without reasons is this guard failing while appearing to pass.
 *
 * <p>
 * <b>It is empty, and that is a finding rather than an oversight.</b> Deriving the population turned
 * up seven offending lines across six pages -- every one of them the same defect, an icon-only
 * <code>p-button</code> with no accessible name -- and all seven were cheap to fix, so none needed
 * excluding. There were no positive <code>tabindex</code> declarations, no click handlers on plain
 * elements and no unmarked decorative icons anywhere in the sixty-seven. The mechanism ships unused
 * on purpose: the next page that cannot be fixed cheaply has somewhere to go that forces a reason.
 * </p>
 */
const EXCLUSIONS: readonly { file: string; reason: string }[] = [];

const EXCLUDED = new Set(EXCLUSIONS.map((exclusion) => exclusion.file));

/** Every `*.page.ts` under the app, relative to it, sorted so a failure lists them predictably. */
function discoverPages(dir: string): string[] {
  const found: string[] = [];

  for (const entry of readdirSync(dir)) {
    const full = join(dir, entry);

    if (statSync(full).isDirectory()) found.push(...discoverPages(full));
    else if (entry.endsWith('.page.ts')) found.push(relative(APP, full).split('\\').join('/'));
  }

  return found.sort();
}

const ALL_PAGES = discoverPages(APP);
const PAGES = ALL_PAGES.filter((file) => !EXCLUDED.has(file));

function read(file: string): string {
  return readFileSync(join(APP, file), 'utf8');
}

/** Every line of every checked page, tagged with where it came from. */
function lines(): { file: string; line: string; number: number }[] {
  return PAGES.flatMap((file) =>
    read(file)
      .split(/\r?\n/)
      .map((line, index) => ({ file, line, number: index + 1 })),
  );
}

function offenders(matches: (line: string) => boolean): string[] {
  return lines()
    .filter(({ line }) => matches(line))
    .map(({ file, line, number }) => `${file}:${number}: ${line.trim()}`);
}

describe('keyboard access on every page (HIS-130, derived in HIS-232)', () => {
  it('finds a population large enough that the glob cannot have quietly stopped matching', () => {
    // The one thing a derived population can still get wrong: a glob that matches nothing passes
    // every check below. This is the derived equivalent of HIS-130's existence test -- it guards the
    // derivation rather than the list.
    expect(ALL_PAGES.length).toBeGreaterThan(50);
    expect(PAGES.length).toBeGreaterThan(50);
  });

  it('every exclusion still names a real page, so the list cannot hide a rename', () => {
    // An exclusion for a file that no longer exists silently stops excluding anything, and the next
    // page to take that name inherits the exemption. This is what HIS-130's existence test protected,
    // moved to the only list that is still hand-kept.
    const stale = EXCLUSIONS.filter((exclusion) => !ALL_PAGES.includes(exclusion.file));

    expect(stale.map((exclusion) => exclusion.file)).toEqual([]);
  });

  it('gives every exclusion a reason, because a bare list is the failure this task fixed', () => {
    const unexplained = EXCLUSIONS.filter((exclusion) => exclusion.reason.trim().length < 20);

    expect(unexplained.map((exclusion) => exclusion.file)).toEqual([]);
  });

  it('declares no positive tabindex, which is what makes a focus order unknowable', () => {
    // A positive tabindex lifts one control out of document order and in front of everything else
    // on the page, including the browser chrome's own order. One is enough to make the rest of the
    // page's order meaningless, which is why this is absolute rather than a count.
    expect(offenders((line) => /tabindex\s*=\s*["']?\s*[1-9]/i.test(line))).toEqual([]);
  });

  it('puts no click handler on a plain div or span without making it reachable', () => {
    // A div that responds to click and nothing else is invisible to the keyboard entirely: no tab
    // stop, no Enter, no Space. Either it is a <button>, or it carries a role and a tabindex.
    expect(
      offenders(
        (line) =>
          /<(div|span|li|td)\b[^>]*\(click\)/.test(line) && (!/tabindex/i.test(line) || !/role\s*=/i.test(line)),
      ),
    ).toEqual([]);
  });

  it('gives every icon-only button an accessible name', () => {
    // A <p-button> with an icon and no label renders as a button whose entire accessible name is
    // empty: a screen reader reads "button" and the user has to guess. PrimeNG takes ariaLabel;
    // a label or an aria-label attribute both count too.
    //
    // This is the check the derived population actually caught: seven lines over six pages, on
    // row-action buttons (remove, edit, view, history) in tables that were written after HIS-130
    // named its ten.
    expect(
      offenders(
        (line) =>
          /<p-button\b/.test(line) &&
          /\bicon=/.test(line) &&
          !/\[?label\]?=/.test(line) &&
          !/ariaLabel/i.test(line) &&
          !/aria-label/i.test(line),
      ),
    ).toEqual([]);
  });

  it('marks decorative icons aria-hidden, so they are not read as content', () => {
    // A bare <i class="pi pi-..."> next to a label is announced as an unnamed graphic between the
    // words. Every one of these is decoration; the text beside it is the content.
    expect(
      offenders((line) => /<i\b[^>]*class=(?:"|')[^"']*\bpi\b/.test(line) && !/aria-hidden/i.test(line)),
    ).toEqual([]);
  });
});
