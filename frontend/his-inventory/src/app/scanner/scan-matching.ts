import { ScanResolution } from '../barcodes/barcode.models';

/** The part of a document line a scan is matched against. */
export interface ScannableLine {
  id: string;
  itemId: string;
  /** Null on a line that accepts any batch of the item. */
  lotNumber?: string | null;
  stockLotId?: string | null;
  /** How many more units the line can take; a line with nothing outstanding is skipped. */
  remaining: number;
}

export type ScanMatch<T extends ScannableLine> =
  | { kind: 'matched'; line: T; units: number }
  | { kind: 'unknown' }
  | { kind: 'not-on-document' }
  | { kind: 'complete' }
  | { kind: 'blocked'; reason: 'recalled' | 'expired'; line: T };

/**
 * Which line a scan belongs to. A code that names a batch goes to the line tracking that batch;
 * otherwise to the first line of the item still owed something, in document order -- which is the
 * order a picker walks. A batch the resolver flags as recalled or expired is refused outright:
 * a scanner beeps and the operator looks up, which is exactly when that must be said.
 */
export function matchScan<T extends ScannableLine>(resolution: ScanResolution, lines: readonly T[]): ScanMatch<T> {
  if (!resolution.resolved || !resolution.itemId) {
    return { kind: 'unknown' };
  }

  const ofItem = lines.filter((line) => line.itemId === resolution.itemId);

  if (ofItem.length === 0) {
    return { kind: 'not-on-document' };
  }

  const byBatch = ofItem.find(
    (line) =>
      (resolution.stockLotId && line.stockLotId === resolution.stockLotId) ||
      (resolution.lotNumber && line.lotNumber && line.lotNumber === resolution.lotNumber),
  );

  const candidates = byBatch ? [byBatch] : ofItem.filter((line) => !line.lotNumber && !line.stockLotId);
  const open = (candidates.length > 0 ? candidates : ofItem).find((line) => line.remaining > 0);

  if (!open) {
    return { kind: 'complete' };
  }

  if (resolution.lotIsRecallBlocked) {
    return { kind: 'blocked', reason: 'recalled', line: open };
  }

  if (resolution.lotIsExpired) {
    return { kind: 'blocked', reason: 'expired', line: open };
  }

  return { kind: 'matched', line: open, units: Math.max(1, resolution.unitsPerScan || 1) };
}
