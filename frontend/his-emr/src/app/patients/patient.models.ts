export type BiologicalSex = 'Unknown' | 'Male' | 'Female' | 'Other';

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
  createdAt: string;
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
}

export const BIOLOGICAL_SEX_OPTIONS: BiologicalSex[] = ['Unknown', 'Male', 'Female', 'Other'];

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

export function fullName(patient: Pick<Patient, 'firstName' | 'lastName' | 'middleName'>): string {
  return patient.middleName
    ? `${patient.firstName} ${patient.middleName} ${patient.lastName}`
    : `${patient.firstName} ${patient.lastName}`;
}

export function calculateAge(dateOfBirth: string): number {
  const dob = new Date(dateOfBirth);
  const today = new Date();
  let age = today.getFullYear() - dob.getFullYear();
  const monthDiff = today.getMonth() - dob.getMonth();

  if (monthDiff < 0 || (monthDiff === 0 && today.getDate() < dob.getDate())) {
    age--;
  }

  return age;
}
