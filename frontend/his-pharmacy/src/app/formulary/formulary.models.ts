import { FormularyStatus } from '../medications/medication.models';

export type FormularyRestrictionType =
  | 'Specialty'
  | 'Indication'
  | 'PatientType'
  | 'PharmacyLocation'
  | 'PrescriberPrivilege'
  | 'AntimicrobialStewardship'
  | 'ApprovalRequired'
  | 'AgeRange';

export interface FormularyRestriction {
  id: string;
  restrictionType: FormularyRestrictionType;
  specialtyItemId: string | null;
  specialtyName: string | null;
  indicationDiagnosisId: string | null;
  indicationName: string | null;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  requiredPrivilegeCode: string | null;
  patientTypeItemId: string | null;
  patientTypeName: string | null;
  minimumAgeYears: number | null;
  maximumAgeYears: number | null;
  notes: string | null;
  isActive: boolean;
}

export interface FormularyEntry {
  id: string;
  medicationConceptId: string;
  medicationCode: string;
  medicationGenericName: string;
  medicationStrength: string | null;
  status: FormularyStatus;
  effectiveFrom: string;
  effectiveTo: string | null;
  version: number;
  supersedesEntryId: string | null;
  requiresApproval: boolean;
  reviewDate: string | null;
  decisionReference: string | null;
  rationaleNotes: string | null;
  decidedByUserId: string | null;
  decidedOn: string | null;
  isInForce: boolean;
  restrictions: FormularyRestriction[];
}

export interface FormularyRestrictionInput {
  restrictionType: FormularyRestrictionType;
  specialtyItemId: string | null;
  indicationDiagnosisId: string | null;
  pharmacyLocationId: string | null;
  requiredPrivilegeCode: string | null;
  patientTypeItemId: string | null;
  minimumAgeYears: number | null;
  maximumAgeYears: number | null;
  notes: string | null;
}

export interface RecordFormularyDecisionRequest {
  medicationConceptId: string;
  status: FormularyStatus;
  effectiveFrom: string;
  requiresApproval: boolean;
  reviewDate: string | null;
  decisionReference: string | null;
  rationaleNotes: string | null;
  restrictions: FormularyRestrictionInput[];
}

export type MedicationAlternativeType = 'Generic' | 'Brand' | 'TherapeuticInterchange' | 'ShortageSubstitute';

export interface MedicationAlternative {
  id: string;
  medicationConceptId: string;
  medicationGenericName: string;
  alternativeConceptId: string;
  alternativeCode: string;
  alternativeGenericName: string;
  alternativeStrength: string | null;
  alternativeType: MedicationAlternativeType;
  rank: number;
  requiresPrescriberApproval: boolean;
  alternativeFormularyStatus: FormularyStatus | null;
  notes: string | null;
  isActive: boolean;
}

export interface SaveMedicationAlternativeRequest {
  medicationConceptId: string;
  alternativeConceptId: string;
  alternativeType: MedicationAlternativeType;
  rank: number;
  requiresPrescriberApproval: boolean;
  notes: string | null;
}
