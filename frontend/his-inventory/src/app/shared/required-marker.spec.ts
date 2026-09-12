import * as fs from 'fs';
import * as path from 'path';

/**
 * The required marker is `{{ label }} <span aria-hidden="true">*</span>` inside a
 * `<label class="inventory-field">`. `.inventory-field` (styles.scss) is a wrapping flex row that lets
 * exactly that span share the label text's line while every other child takes a row of its own; as a
 * flex column it once put every asterisk on a line of its own, across 18 files, for two weeks.
 *
 * Nothing at build time notices a marker written onto some other label class, where the rule does not
 * reach and the asterisk drops again. This does: every marker in the module must sit in a label the
 * frame lays out, and the rule the frame relies on must still be there.
 */
describe('required-field markers', () => {
  const appDir = path.join(__dirname, '..');
  const MARKER = '<span aria-hidden="true">*</span>';

  function templateFiles(dir: string): string[] {
    return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) return templateFiles(full);
      return /\.(page|component)\.ts$/.test(entry.name) ? [full] : [];
    });
  }

  it('every marker sits inside an .inventory-field label, which keeps it on the label line', () => {
    const strays: string[] = [];
    let markers = 0;

    for (const file of templateFiles(appDir)) {
      const source = fs.readFileSync(file, 'utf8');
      let at = source.indexOf(MARKER);

      while (at >= 0) {
        markers++;
        const before = source.slice(0, at);
        const openLabel = before.lastIndexOf('<label');
        const openTag = openLabel >= 0 ? before.slice(openLabel, before.indexOf('>', openLabel) + 1) : '';

        // Belongs to the label only if nothing but text (and inline emphasis) sits between the two.
        const between = before.slice(openLabel + openTag.length).replace(/<\/?(strong|em|b|i)\b[^>]*>/g, '');
        const inLabel = openLabel >= 0 && !between.includes('<');

        if (!inLabel || !/class="[^"]*\binventory-field\b/.test(openTag)) {
          strays.push(`${path.relative(appDir, file)}:${before.split('\n').length}`);
        }

        at = source.indexOf(MARKER, at + MARKER.length);
      }
    }

    expect(markers).toBeGreaterThan(0);
    expect(strays).toEqual([]);
  });

  it('the frame still lays the marker out beside its label text', () => {
    const styles = fs.readFileSync(path.join(appDir, '..', 'styles.scss'), 'utf8');
    const rule = styles.slice(styles.indexOf('.inventory-field {'));

    expect(rule).toMatch(/display:\s*flex;\s*flex-wrap:\s*wrap;/);
    expect(rule).toMatch(/> span\[aria-hidden='true'\]\s*\{\s*flex-basis:\s*auto;/);
  });
});
