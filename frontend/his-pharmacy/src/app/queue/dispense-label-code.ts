import { toSVG } from 'bwip-js/browser';
import { LabelSymbology } from './queue.models';

/**
 * The scannable part of a dispense label, as inline SVG.
 *
 * GS1 DataMatrix is the default: it carries every AI on the label in one small square and the FNC1
 * the parser needs to separate the lot from the serial. bwip-js takes the human-readable element
 * string — `(01)…(17)…(10)…(21)…` — and inserts FNC1 itself (`parsefnc`), so the same text the label
 * prints under the code is what the code encodes. A template that asks for a QR code gets the
 * element string verbatim; the scan endpoint accepts that form too.
 */
export function renderGs1DataMatrixSvg(gs1ElementString: string, symbology: LabelSymbology = 'Gs1DataMatrix'): string {
  const bcid = symbology === 'QrCode' ? 'qrcode' : symbology === 'Code128' ? 'gs1-128' : 'gs1datamatrix';

  try {
    return toSVG({ bcid, text: gs1ElementString, parsefnc: bcid !== 'qrcode', scale: 3, padding: 0 });
  } catch {
    // A code that cannot be drawn must not take the label with it: the text still prints.
    return '';
  }
}
