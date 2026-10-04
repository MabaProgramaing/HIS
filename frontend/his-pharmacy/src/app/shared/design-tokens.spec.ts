import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';

/**
 * No colour is named outside his-shared's tokens.scss (HIS-070): a component that writes `#b45309`
 * looks right in light mode and wrong in dark, and is the one shade of warning that will not match
 * the others. The sweep that took this app to zero is kept at zero here. `index.html`'s
 * `theme-color` meta is the one exemption -- browser chrome cannot read a CSS variable.
 */
const SRC = join(__dirname, '..', '..');
const EXEMPT = new Set(['index.html']);

function walk(dir: string): string[] {
  return readdirSync(dir).flatMap((entry) => {
    const path = join(dir, entry);
    return statSync(path).isDirectory() ? walk(path) : [path];
  });
}

describe('design tokens: no hard-coded colours', () => {
  it('names no colour literal in a stylesheet, template or component', () => {
    const offenders = walk(SRC)
      .filter((path) => /\.(scss|css|html|ts)$/.test(path) && !path.endsWith('.spec.ts'))
      .filter((path) => !EXEMPT.has(relative(SRC, path).replace(/\\/g, '/')))
      .flatMap((path) =>
        readFileSync(path, 'utf8')
          .split(/\r?\n/)
          .map((line, index) => ({ line, index }))
          .filter(({ line }) => hasColourLiteral(line, path))
          .map(({ index, line }) => `${relative(SRC, path).replace(/\\/g, '/')}:${index + 1}: ${line.trim()}`),
      );
    expect(offenders).toEqual([]);
  });
});

/**
 * A hex or rgb()/hsl() literal in code, ignoring comments. A stylesheet counts every hex length;
 * a template or component only the 6- and 8-digit forms, so a template ref such as `#add` or a
 * `#fff` in prose is not mistaken for a colour.
 */
function hasColourLiteral(line: string, path: string): boolean {
  const code = line.replace(/\/\/.*$/, '').replace(/\/\*.*?\*\//g, '');
  if (/\b(?:rgba?|hsla?)\(/.test(code)) return true;
  const lengths = /\.s?css$/.test(path) ? [3, 4, 6, 8] : [6, 8];
  return [...code.matchAll(/#([0-9a-fA-F]+)\b/g)].some(([, hex]) => lengths.includes(hex.length));
}
