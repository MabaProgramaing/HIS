export type BarcodeType = 'Ean13' | 'Upc' | 'Gs1' | 'Internal' | 'Other';

export type LabelPurpose = 'StockLabel' | 'LocationLabel' | 'PickLabel' | 'PatientLabel';

export type LabelSymbology = 'Ean13' | 'Code128' | 'Gs1DataMatrix' | 'QrCode';

export interface ItemBarcode {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  code: string;
  type: BarcodeType;
  /** A carton code stands for more than one unit; booking it as 1 is the failure this prevents. */
  unitsPerScan: number;
  isPrimary: boolean;
  isActive: boolean;
  notes: string | null;
}

export interface LabelTemplate {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  purpose: LabelPurpose;
  symbology: LabelSymbology;
  widthMm: number;
  heightMm: number;
  includeItemName: boolean;
  includeLotNumber: boolean;
  includeExpiryDate: boolean;
  includeQuantity: boolean;
  footerText: string | null;
  isDefault: boolean;
  isActive: boolean;
}

/** What one scan resolved to — item, batch and expiry together, plus anything worth warning about. */
export interface ScanResolution {
  rawCode: string;
  resolved: boolean;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  itemArabicName: string | null;
  unitsPerScan: number;
  gtin: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  serialNumber: string | null;
  stockLotId: string | null;
  lotIsRecallBlocked: boolean;
  lotIsExpired: boolean;
  warnings: string[];
}

export interface AddBarcodeRequest {
  itemId: string;
  code: string;
  type: BarcodeType;
  unitsPerScan: number;
  isPrimary: boolean;
  notes: string | null;
}

export interface CreateLabelTemplateRequest {
  code: string;
  name: string;
  purpose: LabelPurpose;
  symbology: LabelSymbology;
  widthMm: number;
  heightMm: number;
  arabicName: string | null;
  includeItemName: boolean;
  includeLotNumber: boolean;
  includeExpiryDate: boolean;
  includeQuantity: boolean;
  footerText: string | null;
}

export const BARCODE_TYPES: readonly BarcodeType[] = ['Ean13', 'Upc', 'Gs1', 'Internal', 'Other'];

export const LABEL_PURPOSES: readonly LabelPurpose[] = [
  'StockLabel',
  'LocationLabel',
  'PickLabel',
  'PatientLabel',
];

export const LABEL_SYMBOLOGIES: readonly LabelSymbology[] = ['Ean13', 'Code128', 'Gs1DataMatrix', 'QrCode'];
