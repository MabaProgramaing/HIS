/** `name` must match the GreenLand.Domain.Entities.Hr.FacilityType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `facilities.types.*` in the i18n catalogs. */
export const FACILITY_TYPES = [
  { value: 1, name: 'Hospital', translationKey: 'hospital' },
  { value: 2, name: 'Clinic', translationKey: 'clinic' },
  { value: 3, name: 'Laboratory', translationKey: 'laboratory' },
  { value: 4, name: 'Pharmacy', translationKey: 'pharmacy' },
  { value: 5, name: 'RehabilitationCenter', translationKey: 'rehabilitationCenter' },
  { value: 6, name: 'DiagnosticCenter', translationKey: 'diagnosticCenter' },
  { value: 7, name: 'LongTermCareFacility', translationKey: 'longTermCareFacility' },
  { value: 8, name: 'MedicalCenter', translationKey: 'medicalCenter' },
  { value: 99, name: 'Other', translationKey: 'other' },
] as const;

export interface Facility {
  id: string;
  organizationId: string;
  organizationName: string;
  code: string;
  name: string;
  arabicName: string | null;
  type: string;
  country: string | null;
  city: string | null;
  address: string | null;
  timeZone: string | null;
  currency: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateFacilityRequest {
  organizationId: string;
  code: string;
  name: string;
  type: number;
  arabicName: string | null;
  country: string | null;
  city: string | null;
  address: string | null;
  timeZone: string | null;
  currency: string | null;
}

export interface UpdateFacilityRequest {
  id: string;
  name: string;
  type: number;
  arabicName: string | null;
  country: string | null;
  city: string | null;
  address: string | null;
  timeZone: string | null;
  currency: string | null;
}
