import { ScanResolution } from '../barcodes/barcode.models';
import { matchScan, ScannableLine } from './scan-matching';

function resolution(overrides: Partial<ScanResolution> = {}): ScanResolution {
  return {
    rawCode: 'X',
    resolved: true,
    itemId: 'item-a',
    itemCode: 'A',
    itemName: 'Item A',
    itemArabicName: null,
    unitsPerScan: 1,
    gtin: null,
    lotNumber: null,
    expiryDate: null,
    serialNumber: null,
    stockLotId: null,
    lotIsRecallBlocked: false,
    lotIsExpired: false,
    warnings: [],
    ...overrides,
  };
}

const LINES: ScannableLine[] = [
  { id: 'l1', itemId: 'item-a', remaining: 0 },
  { id: 'l2', itemId: 'item-a', remaining: 4 },
  { id: 'l3', itemId: 'item-b', lotNumber: 'LOT-9', stockLotId: 'lot-9', remaining: 2 },
  { id: 'l4', itemId: 'item-b', remaining: 5 },
];

/** A scan goes to the line that is owed it; a bad batch is refused before any count moves. */
describe('matchScan', () => {
  it('goes to the first open line of the item, skipping a line already fulfilled', () => {
    expect(matchScan(resolution(), LINES)).toEqual({ kind: 'matched', line: LINES[1], units: 1 });
  });

  it('prefers the line tracking the scanned batch', () => {
    expect(matchScan(resolution({ itemId: 'item-b', lotNumber: 'LOT-9' }), LINES)).toEqual({
      kind: 'matched',
      line: LINES[2],
      units: 1,
    });
    expect(matchScan(resolution({ itemId: 'item-b', stockLotId: 'lot-9' }), LINES)).toEqual({
      kind: 'matched',
      line: LINES[2],
      units: 1,
    });
  });

  it('sends an unbatched scan of a batch-tracked item to the untracked line', () => {
    expect(matchScan(resolution({ itemId: 'item-b' }), LINES)).toEqual({ kind: 'matched', line: LINES[3], units: 1 });
  });

  it('carries the pack size', () => {
    expect(matchScan(resolution({ unitsPerScan: 12 }), LINES)).toEqual({ kind: 'matched', line: LINES[1], units: 12 });
  });

  it('says why a scan did not land', () => {
    expect(matchScan(resolution({ resolved: false, itemId: null }), LINES)).toEqual({ kind: 'unknown' });
    expect(matchScan(resolution({ itemId: 'item-z' }), LINES)).toEqual({ kind: 'not-on-document' });
    expect(matchScan(resolution(), [LINES[0]])).toEqual({ kind: 'complete' });
  });

  it('refuses a recalled or expired batch, naming the line it would have gone to', () => {
    expect(matchScan(resolution({ lotIsRecallBlocked: true }), LINES)).toEqual({ kind: 'blocked', reason: 'recalled', line: LINES[1] });
    expect(matchScan(resolution({ lotIsExpired: true }), LINES)).toEqual({ kind: 'blocked', reason: 'expired', line: LINES[1] });
  });
});
