/** What kind of label this is (spec §26; HIS-081). The class decides what the label must carry. */
export type PharmacyLabelClass =
  | 'InpatientUnitDose'
  | 'OutpatientPrescription'
  | 'Compounded'
  | 'IvAdmixture'
  | 'Hazardous'
  | 'Repackaged'
  | 'Controlled';

export type LabelLanguageOrder = 'EnglishFirst' | 'ArabicFirst';

export type LabelMismatchRisk = 'Low' | 'High';

/** One toggleable block on a label. */
export type LabelBlock =
  | 'PatientIdentifiers'
  | 'Barcode'
  | 'LotAndExpiry'
  | 'BeyondUseDate'
  | 'StorageLine'
  | 'HazardWarning'
  | 'PharmacyIdentity'
  | 'Directions'
  | 'CounselingLine';

export const LABEL_BLOCKS: LabelBlock[] = [
  'PatientIdentifiers',
  'Barcode',
  'LotAndExpiry',
  'BeyondUseDate',
  'StorageLine',
  'HazardWarning',
  'PharmacyIdentity',
  'Directions',
  'CounselingLine',
];

export const LABEL_CLASSES: PharmacyLabelClass[] = [
  'InpatientUnitDose',
  'OutpatientPrescription',
  'Compounded',
  'IvAdmixture',
  'Hazardous',
  'Repackaged',
  'Controlled',
];

export interface PharmacyLabelTemplate {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  labelClass: PharmacyLabelClass;
  facilityId: string | null;
  widthMm: number;
  heightMm: number;
  languageOrder: LabelLanguageOrder;
  blocks: LabelBlock[];
  /** What this class cannot drop; the editor locks these. */
  mandatoryBlocks: LabelBlock[];
  isDefault: boolean;
  isActive: boolean;
}

export interface SaveLabelTemplateRequest {
  id?: string | null;
  code: string;
  nameEn: string;
  nameAr?: string | null;
  labelClass: PharmacyLabelClass;
  facilityId?: string | null;
  widthMm: number;
  heightMm: number;
  languageOrder: LabelLanguageOrder;
  blocks: LabelBlock[];
  isDefault?: boolean;
}

export interface LabelPrintRecord {
  id: string;
  pharmacyLabelTemplateId: string;
  templateCode: string;
  labelClass: PharmacyLabelClass;
  dispenseId: string;
  dispenseNumber: string;
  dispenseLineId: string | null;
  copies: number;
  isReprint: boolean;
  reprintReasonItemId: string | null;
  reprintReasonName: string | null;
  reprintComment: string | null;
  printedByUserId: string;
  printedByName: string | null;
  printedAt: string;
}

/** The answer to "is this the label I am working on", and how hard a mismatch stops. */
export interface LabelMismatch {
  matches: boolean;
  risk: LabelMismatchRisk;
  isHardStop: boolean;
  labelClass: PharmacyLabelClass;
  expectedSerial: string | null;
  scannedCode: string;
  medicationGenericName: string | null;
  patientName: string | null;
  warnings: string[];
}

export interface RecordPrintRequest {
  dispenseId: string;
  dispenseLineId?: string | null;
  pharmacyLabelTemplateId?: string | null;
  copies?: number;
  isReprint?: boolean;
  reprintReasonItemId?: string | null;
  reprintComment?: string | null;
}
