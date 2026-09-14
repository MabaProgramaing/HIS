import { DispenseStatus } from '../queue/queue.models';

/** What `POST pharmacy/scan` came back with (HIS-067); `kind` says which part is filled. */
export type PharmacyScanKind = 'dispense-line' | 'manifest' | 'register-location';

export interface DispenseScanResolution {
  dispenseId: string;
  dispenseNumber: string;
  dispenseLineId: string;
  lineOrdinal: number;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationGenericName: string;
  brandName: string;
  quantity: number;
  lotNumber: string | null;
  expiryDate: string | null;
  status: DispenseStatus;
  warnings: string[];
}

export interface ManifestScanLine {
  dispenseId: string;
  dispenseNumber: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  bedCode: string | null;
  medicationDisplay: string;
  productName: string;
  quantity: number;
  lotNumber: string | null;
  delivered: boolean;
}

export interface ManifestScan {
  manifestKey: string;
  wardId: string | null;
  wardName: string | null;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  windowStart: string;
  deliveredCount: number;
  lines: ManifestScanLine[];
}

export interface RegisterLocationProduct {
  medicationProductId: string;
  productBrandName: string;
  medicationConceptId: string;
  medicationName: string;
  stockLotId: string | null;
  lotNumber: string | null;
  expectedBalance: number;
  lastCountedAt: string | null;
}

export interface RegisterLocationScan {
  pharmacyLocationId: string;
  code: string;
  name: string;
  allowsControlledDrugs: boolean;
  products: RegisterLocationProduct[];
}

export interface PharmacyScanResolution {
  kind: PharmacyScanKind;
  dispenseLine: DispenseScanResolution | null;
  manifest: ManifestScan | null;
  registerLocation: RegisterLocationScan | null;
}

/** What the last scan did, said the way a glance at the screen needs it: a colour and one line. */
export interface ScanEcho {
  code: string;
  outcome: 'accepted' | 'rejected';
  message: string;
}
