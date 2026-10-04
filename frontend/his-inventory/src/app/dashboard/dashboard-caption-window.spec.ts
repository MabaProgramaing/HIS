import * as fs from 'fs';
import * as path from 'path';

/**
 * The dashboard chart captions state the window the server actually used (HIS-194).
 *
 * The defect: `en.json` and `ar.json` each wrote the numbers into the sentence — *"Top 10 items by
 * quantity issued, last 3 months."* — while `top` and `monthsBack` are request parameters a caller can
 * change. A caller asking for six months read a caption that said three.
 *
 * **The clamp made it worse quietly.** `GetTopConsumedItemsQueryHandler` reduces an out-of-range request
 * to its default (`request.MonthsBack is < 1 or > 36 ? 3 : request.MonthsBack`), so a request for 48
 * months came back as 3 and the caption was then accidentally right. A caption that is wrong only for
 * some inputs is harder to notice than one that is always wrong.
 *
 * This file guards the half that lives in the catalogues, because that is where the numerals were and
 * where a future edit would put them back. The page-side half — that the value handed to the caption is
 * the one the response carried — is in `dashboard.page.spec.ts`.
 */
describe('dashboard chart captions (HIS-194)', () => {
  const locales = path.join(__dirname, '..', '..', '..', 'public', 'i18n');

  function charts(file: string): Record<string, string> {
    return JSON.parse(fs.readFileSync(path.join(locales, file), 'utf8')).dashboard.charts;
  }

  const english = charts('en.json');
  const arabic = charts('ar.json');

  /** Every key whose sentence names a window or a row count, and the placeholders each one must carry. */
  const WINDOWED: ReadonlyArray<readonly [string, readonly string[]]> = [
    ['topConsumedItemsCaption', ['{{top}}', '{{months}}']],
    ['topConsumedItemsAriaLabel', ['{{months}}']],
    ['noConsumptionInWindow', ['{{months}}']],
    ['consumptionTrendCaption', ['{{months}}']],
    ['consumptionTrendAriaLabel', ['{{months}}']],
    ['noTrendInWindow', ['{{months}}']],
    ['stockMovementCaption', ['{{months}}']],
    ['noStockMovementDetail', ['{{months}}']],
  ];

  it.each(WINDOWED)('%s carries its placeholders in both languages', (key, placeholders) => {
    for (const placeholder of placeholders) {
      expect(english[key]).toContain(placeholder);
      expect(arabic[key]).toContain(placeholder);
    }
  });

  it('leaves no numeral for either value in either catalogue', () => {
    // The assertion the defect would have failed. Any digit in one of these sentences is a window or a
    // row count written down a second time -- the whole thing this task removed.
    for (const [key] of WINDOWED) {
      expect(english[key].replace(/\{\{\w+\}\}/g, '')).not.toMatch(/\d/);
      expect(arabic[key].replace(/\{\{\w+\}\}/g, '')).not.toMatch(/[\d٠-٩]/);
    }
  });

  it('reads as a whole sentence once the values are substituted', () => {
    // Not a tautology: it is the assertion that the placeholders sit where the numbers were, rather than
    // being appended somewhere that happens to satisfy the "contains" check above.
    const render = (template: string, values: Record<string, number>) =>
      template.replace(/\{\{(\w+)\}\}/g, (_, name: string) => String(values[name]));

    expect(render(english.topConsumedItemsCaption, { top: 7, months: 6 })).toBe(
      'Top 7 items by quantity issued, last 6 months.',
    );
    expect(render(english.consumptionTrendCaption, { months: 24 })).toBe(
      'Total quantity issued per month, last 24 months.',
    );
    expect(render(english.stockMovementCaption, { months: 6 })).toBe(
      'Total inbound and outbound quantity per warehouse, last 6 months.',
    );
  });

  it('keeps the Arabic house form for a counted noun', () => {
    // ar.json already settled this for days -- "{{days}} يوماً" in five existing keys -- and a placeholder
    // cannot carry Arabic's plural agreement (3-10 takes أشهر, 11+ takes شهراً) in one string. Following
    // the form the catalogue already uses is the consistent answer; a per-number plural would need real
    // plural support, which ngx-translate is not configured for here.
    expect(arabic.topConsumedItemsCaption).toContain('{{months}} شهراً');
    expect(arabic.consumptionTrendCaption).toContain('{{months}} شهراً');
    expect(arabic.stockMovementCaption).toContain('{{months}} شهراً');
  });

  it('no longer names a window in a key', () => {
    // The old keys were noConsumption3Months and noConsumption12Months: a key that names the number is
    // the same defect one layer up, and renaming is what stops the next reader trusting it.
    expect(Object.keys(english).filter((key) => /\d/.test(key))).toEqual([]);
    expect(Object.keys(arabic).filter((key) => /\d/.test(key))).toEqual([]);
  });
});
