import { toSVG } from 'bwip-js/browser';
import { LabelSymbology } from '../barcodes/barcode.models';

/** bwip-js's name for each symbology a label template can ask for. */
const BWIP_ID: Readonly<Record<LabelSymbology, string>> = {
  Ean13: 'ean13',
  Code128: 'code128',
  Gs1DataMatrix: 'gs1datamatrix',
  QrCode: 'qrcode',
};

/**
 * The scannable part of a stock label, as inline SVG -- the inventory counterpart of pharmacy's
 * `renderGs1DataMatrixSvg`, kept in its own module for the same two reasons: bwip-js is a large
 * dependency that nothing else in this app wants to pull in, and a label that fails to draw must
 * not take the rest of the label with it.
 *
 * <p>
 * Vector rather than a bitmap, deliberately. The backend refuses to render labels at all -- see the
 * note on `BarcodesController`'s create-template endpoint: <i>"rendering belongs to the printer
 * driver, and baking a bitmap here would freeze the layout against every printer the hospital ever
 * buys."</i> SVG at real millimetre size keeps that true: the driver rasterises at whatever density
 * the printer has, so the same template prints crisply on a 203dpi label printer and a 600dpi
 * laser.
 * </p>
 *
 * @returns the SVG markup, or `null` if this code cannot be expressed in this symbology -- most
 *   often an EAN-13 template pointed at something that is not a valid 13-digit article number.
 */
export function renderItemBarcodeSvg(code: string, symbology: LabelSymbology): string | null {
  try {
    return toSVG({ bcid: BWIP_ID[symbology], text: code, scale: 3, height: 10, padding: 0, includetext: false });
  } catch {
    return null;
  }
}
