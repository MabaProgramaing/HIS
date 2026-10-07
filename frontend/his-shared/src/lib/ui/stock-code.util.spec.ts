import { composeStockCode } from './stock-code.util';

/**
 * The composed identifier is what a storekeeper is sent to fetch something by, so the cases that
 * matter are the ones where half of it is missing: a blank place must not leave a leading separator
 * that reads as a lost value, and a blank item must not produce a code for nothing.
 */
describe('composeStockCode', () => {
  it('puts the place first, then the item', () => {
    expect(composeStockCode('MAIN', 'ITEM-0012')).toBe('MAIN-ITEM-0012');
  });

  it('falls back to the bare item code when there is no place', () => {
    // The turnover and slow-moving reports aggregate across warehouses on purpose, so they have no
    // place to name. `-ITEM-0012` would read as a value that failed to load.
    expect(composeStockCode(null, 'ITEM-0012')).toBe('ITEM-0012');
    expect(composeStockCode(undefined, 'ITEM-0012')).toBe('ITEM-0012');
    expect(composeStockCode('', 'ITEM-0012')).toBe('ITEM-0012');
    expect(composeStockCode('   ', 'ITEM-0012')).toBe('ITEM-0012');
  });

  it('trims either side rather than composing the whitespace in', () => {
    expect(composeStockCode('  MAIN  ', '  ITEM-0012  ')).toBe('MAIN-ITEM-0012');
  });

  it('composes a place code that is itself hyphenated', () => {
    // Warehouse codes are free text up to 32 characters, so one may well contain a hyphen. The
    // result is still readable; it is simply not splittable, which is why nothing parses it.
    expect(composeStockCode('MAIN-A', 'ITEM-0012')).toBe('MAIN-A-ITEM-0012');
  });

  it('yields nothing rather than a stray separator when the item code is missing too', () => {
    expect(composeStockCode(null, null)).toBe('');
    expect(composeStockCode(null, undefined)).toBe('');
  });

  it('shows the item half is absent rather than passing the place off as a stock code', () => {
    // No current DTO has a nullable item code, so this documents the edge rather than designing
    // for it. The trailing separator is the point: "MAIN" alone would read as a valid code for
    // something, when in fact we do not know what.
    expect(composeStockCode('MAIN', '')).toBe('MAIN-');
  });
});
