export type MedicationRoute =
  | 'Oral'
  | 'IV'
  | 'IM'
  | 'Subcutaneous'
  | 'Topical'
  | 'Inhalation'
  | 'Rectal'
  | 'Sublingual'
  | 'Ophthalmic'
  | 'Otic'
  | 'Nasal'
  | 'Other';

export type MedicationOrderStatus = 'Active' | 'Completed' | 'Discontinued' | 'OnHold' | 'Cancelled';

export type MedicationSource = 'Inpatient' | 'Outpatient' | 'Home';

export interface MedicationOrder {
  id: string;
  patientId: string;
  encounterId: string;
  medicationName: string;
  genericName: string | null;
  brand: string | null;
  strength: string | null;
  dose: string;
  route: MedicationRoute;
  frequency: string;
  duration: string | null;
  timing: string | null;
  startDate: string;
  endDate: string | null;
  indication: string | null;
  prescriberId: string;
  prescriberName: string | null;
  status: MedicationOrderStatus;
  source: MedicationSource;
  instructions: string | null;
  discontinuationReason: string | null;
}

export interface PrescribeMedicationRequest {
  patientId: string;
  encounterId: string;
  medicationName: string | null;
  dose: string;
  route: MedicationRoute;
  frequency: string;
  startDate: string;
  source: MedicationSource;
  genericName: string | null;
  brand: string | null;
  strength: string | null;
  duration: string | null;
  timing: string | null;
  endDate: string | null;
  indication: string | null;
  instructions: string | null;
  medicationDefinitionId?: string | null;
  doseValue?: number | null;
  doseUnitItemId?: string | null;
  frequencyItemId?: string | null;
  durationDays?: number | null;
  indicationDiagnosisId?: string | null;
}

export const MEDICATION_ROUTE_OPTIONS: MedicationRoute[] = [
  'Oral',
  'IV',
  'IM',
  'Subcutaneous',
  'Topical',
  'Inhalation',
  'Rectal',
  'Sublingual',
  'Ophthalmic',
  'Otic',
  'Nasal',
  'Other',
];

export const MEDICATION_SOURCE_OPTIONS: MedicationSource[] = ['Inpatient', 'Outpatient', 'Home'];

/** Forward-transition targets only -- Discontinue is a separate action since it requires a reason. */
export const MEDICATION_FORWARD_STATUS_OPTIONS: MedicationOrderStatus[] = ['Active', 'OnHold', 'Completed'];

/**
 * What the pharmacy has done with one prescription. Read-only on this side -- the EMR sends the
 * order and pharmacy owns every status on it.
 */
export interface MedicationOrderPharmacyStatus {
  medicationOrderId: string;
  status: string;
  isVerifiedForCurrentVersion: boolean;
  openClarificationCount: number;
  dispensedQuantity: number;
  requestedQuantity: number | null;
  remainingQuantity: number | null;
  pharmacyLocationName: string | null;
  receivedAt: string;
}
