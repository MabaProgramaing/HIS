import * as fs from 'fs';
import * as path from 'path';
import { INVENTORY_NAV_ROWS, InventoryNavEntry, isFamily } from './inventory-nav.data';

/**
 * The sidebar hides what the caller cannot open; the route refuses it. Two mechanisms reading two
 * copies of the same fact, and the value of filtering the nav depends on them agreeing.
 *
 * Both ways of disagreeing are real bugs that no build catches: a nav code stricter than the
 * route's hides a page from someone the server would admit, and a nav code looser than the route's
 * offers a tab that lands on /access-denied. Families make this worth asserting rather than
 * eyeballing, because a family's own link is computed from whichever tab survived filtering -- so
 * one wrong code moves where a whole row points.
 *
 * his-hr has the first shape of this gap today: its tabs carry a `permission` with no matching
 * `data.permission` on the route, so hiding a tab there does not stop anyone typing its URL.
 */
describe('inventory nav and routes agree on permissions', () => {
  const appDir = path.join(__dirname, '..');

  /** The code on the module shell, which every child inherits when it declares none of its own. */
  const MODULE_PERMISSION = 'module:inventory';

  const read = (file: string) => fs.readFileSync(file, 'utf-8').split('\r\n').join('\n');

  /**
   * Walks `app.routes.ts`, following each `loadChildren` into its own route table, and returns the
   * effective permission for every user-enterable path.
   */
  const routePermissions = (() => {
    const source = read(path.join(appDir, 'app.routes.ts'));
    const map = new Map<string, string>();

    const starts = [...source.matchAll(/path: '([^']*)'/g)];

    starts.forEach((start, i) => {
      const segment = start[1];
      const body = source.slice(start.index, i + 1 < starts.length ? starts[i + 1].index : source.length);

      if (!segment || body.includes('redirectTo')) {
        return;
      }

      const childTable = body.match(/import\('\.\/routes\/([^']+)'\)/)?.[1];

      if (!childTable) {
        // Declared inline in app.routes.ts, so its own data (or the shell's) applies.
        map.set(segment, body.match(/permission: '([^']+)'/)?.[1] ?? MODULE_PERMISSION);
        return;
      }

      const childSource = read(path.join(appDir, 'routes', `${childTable}.ts`));
      const childStarts = [...childSource.matchAll(/path: '([^']*)'/g)];

      childStarts.forEach((child, j) => {
        const childBody = childSource.slice(
          child.index,
          j + 1 < childStarts.length ? childStarts[j + 1].index : childSource.length,
        );

        if (childBody.includes('redirectTo')) {
          return;
        }

        const full = child[1] ? `${segment}/${child[1]}` : segment;
        map.set(full, childBody.match(/permission: '([^']+)'/)?.[1] ?? MODULE_PERMISSION);
      });
    });

    return map;
  })();

  const navEntries: InventoryNavEntry[] = INVENTORY_NAV_ROWS.flatMap((row) =>
    isFamily(row) ? row.tabs : [row],
  );

  it('found the route tables', () => {
    // A silent parse failure would make every assertion below pass for the wrong reason.
    expect(routePermissions.size).toBeGreaterThan(70);
  });

  it('points every sidebar destination at a route that exists', () => {
    const orphans = navEntries
      .map((entry) => entry.routerLink.replace(/^\//, ''))
      .filter((route) => !routePermissions.has(route));

    expect(orphans).toEqual([]);
  });

  it('asks for exactly the permission the route enforces', () => {
    const mismatched = navEntries
      .map((entry) => ({ route: entry.routerLink.replace(/^\//, ''), nav: entry.permission }))
      .filter(({ route }) => routePermissions.has(route))
      .map((row) => ({ ...row, onRoute: routePermissions.get(row.route) }))
      .filter((row) => row.nav !== row.onRoute)
      .map((row) => `${row.route}: nav=${row.nav} route=${row.onRoute}`);

    expect(mismatched).toEqual([]);
  });
});
