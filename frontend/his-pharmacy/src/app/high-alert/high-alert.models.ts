/** The kinds of medicine a facility governs separately (spec §21; HIS-086). */
export type HighAlertMedicationClass = 'HighAlert' | 'Controlled' | 'Hazardous' | 'LookAlikeSoundAlike';

/** What has to happen before a medicine of that class leaves the counter. */
export type HighAlertControl =
  | 'None'
  | 'IndependentDoubleCheck'
  | 'BarcodeConfirmation'
  | 'WorkflowApproval'
  | 'ExplicitConfirmation';

export interface LasaGroupMember {
  medicationConceptId: string;
  medicationCode: string;
  genericNameEn: string;
  genericNameAr: string | null;
  tallManName: string | null;
  /** What a screen should print: the tall-man form where approved, the plain name otherwise. */
  displayName: string;
  displayOrder: number;
}

export interface LasaGroup {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  facilityId: string | null;
  approvedByUserId: string | null;
  approvedByName: string | null;
  approvedOn: string | null;
  isApproved: boolean;
  effectiveFrom: string;
  effectiveTo: string | null;
  isActive: boolean;
  notes: string | null;
  members: LasaGroupMember[];
}

/** What a search result has to say about a medicine that is confusable with another. */
export interface LasaAdvisory {
  medicationConceptId: string;
  lasaGroupId: string;
  lasaGroupCode: string;
  groupName: string;
  displayName: string;
  tallManName: string | null;
  isApproved: boolean;
  confusableWith: LasaGroupMember[];
}

export interface HighAlertPolicy {
  id: string | null;
  facilityId: string | null;
  medicationClass: HighAlertMedicationClass;
  control: HighAlertControl;
  allowOverride: boolean;
  source: string;
}

export interface HighAlertOverride {
  id: string;
  dispenseId: string;
  dispenseNumber: string;
  medicationConceptId: string;
  medicationGenericName: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  medicationClass: HighAlertMedicationClass;
  control: HighAlertControl;
  reasonItemId: string;
  reasonName: string | null;
  comment: string | null;
  overriddenByUserId: string;
  overriddenByName: string;
  overriddenAt: string;
}

export interface SaveLasaGroupRequest {
  code: string;
  nameEn: string;
  effectiveFrom: string;
  members: { medicationConceptId: string; tallManName: string | null; displayOrder: number }[];
  id?: string | null;
  nameAr?: string | null;
  facilityId?: string | null;
  effectiveTo?: string | null;
  notes?: string | null;
}
