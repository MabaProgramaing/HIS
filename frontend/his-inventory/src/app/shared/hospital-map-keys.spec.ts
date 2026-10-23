import * as fs from 'fs';
import * as path from 'path';
import { FACILITY_SPACE_TYPES } from '@greenland/his-shared';

/**
 * The 3D hospital map is a shared component, but its words live in each host app's catalog under
 * `hospitalMap.*`. This app's template-key guard only reads this app's sources, so without this a key
 * added to the shared map would show up here as its raw key. Checks every whole-literal key the map
 * asks for, plus the ones it builds at runtime (space uses, bed statuses, occupancy).
 */
describe('hospital map catalog keys', () => {
  type Catalog = { [key: string]: string | Catalog };
  const read = (lang: string): Catalog =>
    JSON.parse(fs.readFileSync(path.join(__dirname, `../../../public/i18n/${lang}.json`), 'utf-8'));
  const source = fs.readFileSync(
    path.join(__dirname, '../../../../his-shared/src/lib/ui/hospital-map/hospital-map.component.ts'),
    'utf-8',
  );

  function has(catalog: Catalog, key: string): boolean {
    let node: string | Catalog | undefined = catalog;
    for (const segment of key.split('.')) {
      if (typeof node !== 'object' || !(segment in node)) return false;
      node = node[segment];
    }
    return typeof node === 'string' && node.trim().length > 0;
  }

  const literalKeys = [...source.matchAll(/'(hospitalMap(?:\.[A-Za-z][A-Za-z0-9]*)+)'\s*\|\s*translate/g)].map((m) => m[1]);
  const runtimeKeys = [
    ...FACILITY_SPACE_TYPES.map((type) => `hospitalMap.type.${type}`),
    ...['Available', 'Occupied', 'OutOfService'].map((status) => `hospitalMap.bedStatus.${status}`),
  ];

  it('finds the keys the map uses', () => {
    expect(literalKeys.length).toBeGreaterThan(30);
  });

  it.each(['en', 'ar'])('has every hospital map key in %s.json', (lang) => {
    const catalog = read(lang);
    expect([...literalKeys, ...runtimeKeys].filter((key) => !has(catalog, key))).toEqual([]);
  });
});
