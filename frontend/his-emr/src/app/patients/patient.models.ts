export type BiologicalSex = 'Unknown' | 'Male' | 'Female' | 'Other';

export type PatientConfidentialityLevel = 'Normal' | 'Sensitive' | 'Restricted';

export type BloodType =
  | 'Unknown'
  | 'APositive'
  | 'ANegative'
  | 'BPositive'
  | 'BNegative'
  | 'ABPositive'
  | 'ABNegative'
  | 'OPositive'
  | 'ONegative';

export interface Patient {
  id: string;
  mrn: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  dateOfBirth: string;
  biologicalSex: BiologicalSex;
  gender: string | null;
  bloodType: BloodType;
  phoneNumber: string | null;
  email: string | null;
  addressLine: string | null;
  city: string | null;
  nationalId: string | null;
  isActive: boolean;
  confidentialityLevel: PatientConfidentialityLevel;
  createdAt: string;
  passportNumber: string | null;
  externalIdentifiers: string | null;
  arabicName: string | null;
  maritalStatusItemId: string | null;
  maritalStatus: string | null;
  nationalityItemId: string | null;
  nationality: string | null;
  preferredLanguageItemId: string | null;
  preferredLanguage: string | null;
  occupationItemId: string | null;
  occupation: string | null;
  cityItemId: string | null;
  secondaryPhoneNumber: string | null;
  country: string | null;
  emergencyContactName: string | null;
  emergencyContactRelationItemId: string | null;
  emergencyContactRelation: string | null;
  emergencyContactPhone: string | null;
  guardianName: string | null;
  guardianRelationItemId: string | null;
  guardianRelation: string | null;
  guardianPhone: string | null;
  guardianAuthorizationInfo: string | null;
  isDeceased: boolean;
  deceasedAt: string | null;
  isVip: boolean;
}

export interface UpdatePatientExtendedDemographicsRequest {
  patientId: string;
  passportNumber: string | null;
  externalIdentifiers: string | null;
  arabicName: string | null;
  maritalStatusItemId: string | null;
  nationalityItemId: string | null;
  preferredLanguageItemId: string | null;
  occupationItemId: string | null;
  cityItemId: string | null;
  secondaryPhoneNumber: string | null;
  country: string | null;
  emergencyContactName: string | null;
  emergencyContactRelationItemId: string | null;
  emergencyContactRelation: string | null;
  emergencyContactPhone: string | null;
  guardianName: string | null;
  guardianRelationItemId: string | null;
  guardianRelation: string | null;
  guardianPhone: string | null;
  guardianAuthorizationInfo: string | null;
}

/** A patient search hit: identity plus the operational context the search screen shows (spec §13). */
export interface PatientSearchResult {
  id: string;
  mrn: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  arabicName: string | null;
  dateOfBirth: string;
  biologicalSex: BiologicalSex;
  phoneNumber: string | null;
  nationalId: string | null;
  isActive: boolean;
  isDeceased: boolean;
  isVip: boolean;
  confidentialityLevel: PatientConfidentialityLevel;
  hasActiveAdmission: boolean;
  currentWardName: string | null;
  currentBedCode: string | null;
  lastEncounterAt: string | null;
  lastEncounterType: string | null;
}

export interface DuplicateCandidate {
  patientId: string;
  mrn: string;
  fullName: string;
  dateOfBirth: string;
  nationalId: string | null;
  phoneNumber: string | null;
  score: number;
  matchedOn: string[];
}

export interface CreatePatientRequest {
  firstName: string;
  lastName: string;
  middleName: string | null;
  dateOfBirth: string;
  biologicalSex: BiologicalSex;
  gender: string | null;
  bloodType: BloodType;
  phoneNumber: string | null;
  email: string | null;
  addressLine: string | null;
  city: string | null;
  nationalId: string | null;
}

export interface UpdatePatientDemographicsRequest {
  id: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  biologicalSex: BiologicalSex;
  gender: string | null;
  bloodType: BloodType;
  phoneNumber: string | null;
  email: string | null;
  addressLine: string | null;
  city: string | null;
  nationalId: string | null;
  dateOfBirth: string;
}

/** The two values a new or edited patient may take; Unknown/Other survive only on legacy records. */
export const BIOLOGICAL_SEX_OPTIONS: { value: BiologicalSex; labelKey: string }[] = [
  { value: 'Male', labelKey: 'emr.s.sexMale' },
  { value: 'Female', labelKey: 'emr.s.sexFemale' },
];

export const BLOOD_TYPE_OPTIONS: BloodType[] = [
  'Unknown',
  'APositive',
  'ANegative',
  'BPositive',
  'BNegative',
  'ABPositive',
  'ABNegative',
  'OPositive',
  'ONegative',
];

export const PATIENT_CONFIDENTIALITY_LEVEL_OPTIONS: PatientConfidentialityLevel[] = ['Normal', 'Sensitive', 'Restricted'];

export function fullName(patient: Pick<Patient, 'firstName' | 'lastName' | 'middleName'>): string {
  return patient.middleName
    ? `${patient.firstName} ${patient.middleName} ${patient.lastName}`
    : `${patient.firstName} ${patient.lastName}`;
}

export function calculateAge(dateOfBirth: string): number {
  // Parsed from local calendar components rather than `new Date(dateOfBirth)` -- a date-only ISO
  // string parses as UTC midnight, which drifts a day off local "today" near midnight depending
  // on the viewer's timezone offset.
  const [year, month, day] = dateOfBirth.split('-').map(Number);
  const today = new Date();
  let age = today.getFullYear() - year;
  const monthDiff = today.getMonth() - (month - 1);

  if (monthDiff < 0 || (monthDiff === 0 && today.getDate() < day)) {
    age--;
  }

  return age;
}

/**
 * Narrows a patient search to who *has* something rather than who is *called* something.
 * diagnosisDefinitionId is the one to reach for -- it matches the coded definition, so it finds the
 * condition however the clinician phrased it. conditionSearch is the fallback for records recorded
 * before coding.
 */
export interface PatientClinicalFilters {
  diagnosisDefinitionId?: string | null;
  conditionSearch?: string | null;
  encounterType?: string | null;
  departmentItemId?: string | null;
  admittedOnly?: boolean | null;
  seenSince?: string | null;
}
