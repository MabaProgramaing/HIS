import { readFileSync, readdirSync, statSync } from 'fs';
import { join } from 'path';

const FIELDS_ROOT = join(__dirname, '..', '..', 'fields');

function listSourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((entry) => {
    const fullPath = join(dir, entry);

    if (statSync(fullPath).isDirectory()) {
      return listSourceFiles(fullPath);
    }

    return entry.endsWith('.ts') && !entry.endsWith('.spec.ts') ? [fullPath] : [];
  });
}

/**
 * Architecture dependency rule #1, enforced as a real test rather than just a comment: "Standalone
 * field components import Angular/PrimeNG and shared field contracts/utilities only; no imports
 * from `dynamic-form` are permitted." A field that imported the engine/registries/rules would
 * stop working standalone -- exactly the coupling Phase 1-3 were built to avoid. Also the Phase 6
 * gate: "no field imports dynamic-form internals."
 */
describe('fields/ never imports dynamic-form/', () => {
  it('contains no import statement referencing "dynamic-form" anywhere under fields/', () => {
    const files = listSourceFiles(FIELDS_ROOT);
    expect(files.length).toBeGreaterThan(0); // sanity: the scan itself found real files

    const offenders = files.filter((file) => /from\s+['"][^'"]*dynamic-form/.test(readFileSync(file, 'utf8')));

    expect(offenders).toEqual([]);
  });
});
