import * as fs from 'fs';
import * as path from 'path';

/**
 * Every `var(--gl-…)` this app references must be a token somebody defined. A name that resolves
 * to nothing fails silently -- the browser default steps in -- which is how audit-log identifiers
 * rendered in the body font and recall text lost its leading for weeks (HIS-018 note, HIS-039).
 *
 * "Defined" means declared in his-shared's `tokens.scss`, or as a custom property anywhere in
 * his-shared or in this app's own stylesheets (component-level properties such as the module
 * nav's `--gl-module-nav-*` are set by the shell and read with a fallback).
 */
describe('design-token references', () => {
  const inventorySrc = path.join(__dirname, '..', '..');
  const sharedSrc = path.join(inventorySrc, '..', '..', 'his-shared', 'src');

  function walk(dir: string, match: RegExp): string[] {
    return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) return entry.name === 'node_modules' ? [] : walk(full, match);
      return match.test(entry.name) ? [full] : [];
    });
  }

  it('resolve to a defined token', () => {
    const defined = new Set<string>();

    for (const file of [...walk(sharedSrc, /\.scss$/), ...walk(inventorySrc, /\.scss$/)]) {
      for (const name of fs.readFileSync(file, 'utf8').matchAll(/(--gl-[a-z0-9-]+)\s*:/g)) {
        defined.add(name[1]);
      }
    }

    const unresolved = new Map<string, string[]>();

    for (const file of walk(inventorySrc, /\.(scss|ts)$/)) {
      if (file.endsWith('.spec.ts')) continue;

      for (const use of fs.readFileSync(file, 'utf8').matchAll(/var\((--gl-[a-z0-9-]+)/g)) {
        if (!defined.has(use[1])) {
          unresolved.set(use[1], [...(unresolved.get(use[1]) ?? []), path.relative(inventorySrc, file)]);
        }
      }
    }

    expect(Object.fromEntries(unresolved)).toEqual({});
    expect(defined.has('--gl-font-family-mono')).toBe(true);
    expect(defined.has('--gl-line-height-relaxed')).toBe(true);
  });
});
