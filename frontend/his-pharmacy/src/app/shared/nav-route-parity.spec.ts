import * as fs from 'fs';
import * as path from 'path';
import { PHARMACY_NAV_ROWS, PharmacyNavEntry, isFamily } from './pharmacy-nav.data';

/**
 * The sidebar hides what the caller cannot open; the route refuses it. Those are two separate
 * mechanisms reading two separate copies of the same fact, and the whole value of filtering the nav
 * depends on them agreeing.
 *
 * Both ways of disagreeing are real bugs, and neither shows up in a build:
 *
 *  - the nav names a code the route does not, so a page is hidden from someone the server would
 *    have let in -- the failure the pharmacy sidebar's old "filters nothing" comment was written to
 *    avoid, and the reason every code here was traced to its endpoint rather than guessed;
 *  - the route names a code the nav does not, so the sidebar offers a tab that lands on
 *    /access-denied.
 *
 * his-hr has the first shape of this gap today: its tabs carry a `permission` with no matching
 * `data.permission` on the route, so hiding a tab there does not stop anyone typing its URL. This
 * test is what keeps pharmacy from drifting the same way.
 */
describe('pharmacy nav and routes agree on permissions', () => {
  /** route path (no leading slash) -> the `data.permission` on that route, if it has one. */
  const routePermissions = (() => {
    const source = fs
      .readFileSync(path.join(__dirname, '../app.routes.ts'), 'utf-8')
      .split('\r\n')
      .join('\n');

    const map = new Map<string, string | null>();

    // Each route object starts at its `path:` and runs to the next one, so a `data.permission`
    // found in that window belongs to this route and no other.
    const starts = [...source.matchAll(/path: '([^']*)'/g)];

    starts.forEach((start, i) => {
      const body = source.slice(start.index, i + 1 < starts.length ? starts[i + 1].index : source.length);

      if (body.includes('redirectTo')) {
        return;
      }

      map.set(start[1], body.match(/permission: '([^']+)'/)?.[1] ?? null);
    });

    return map;
  })();

  const navEntries: PharmacyNavEntry[] = PHARMACY_NAV_ROWS.flatMap((row) =>
    isFamily(row) ? row.tabs : [row],
  );

  it('found the route table', () => {
    // If the parse silently returned nothing, every assertion below would pass for the wrong reason.
    expect(routePermissions.size).toBeGreaterThan(60);
  });

  it('points every sidebar destination at a route that exists', () => {
    const orphans = navEntries
      .map((entry) => entry.routerLink.replace(/^\//, ''))
      .filter((route) => !routePermissions.has(route));

    expect(orphans).toEqual([]);
  });

  it('asks for exactly the permission the route enforces', () => {
    const mismatched = navEntries
      .map((entry) => ({
        route: entry.routerLink.replace(/^\//, ''),
        nav: entry.permission,
      }))
      .filter(({ route }) => routePermissions.has(route))
      .map((row) => ({ ...row, onRoute: routePermissions.get(row.route) ?? null }))
      .filter((row) => row.nav !== row.onRoute)
      .map((row) => `${row.route}: nav=${row.nav} route=${row.onRoute}`);

    expect(mismatched).toEqual([]);
  });

  it('leaves no gated route unreachable from the sidebar', () => {
    // A route behind a permission that no sidebar entry leads to is a page someone was granted and
    // cannot find. Routes opened from another screen rather than from the menu are listed here with
    // the reason, so that a page that becomes unreachable by accident still fails this test.
    const openedFromElsewhere = new Map([
      ['', 'the module shell itself, which carries the module:pharmacy gate for every child'],
      ['medications/new', 'the create form, opened by the button on the medications list'],
      ['handheld/delivery', 'one of the three big targets on the handheld hub'],
      ['handheld/count', 'one of the three big targets on the handheld hub'],
    ]);

    const reachable = new Set(navEntries.map((entry) => entry.routerLink.replace(/^\//, '')));

    const unreachable = [...routePermissions.entries()]
      .filter(([route, permission]) => permission !== null && !route.includes(':'))
      .filter(([route]) => !reachable.has(route) && !openedFromElsewhere.has(route))
      .map(([route]) => route);

    expect(unreachable).toEqual([]);
  });
});
