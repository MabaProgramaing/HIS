/** `name` must match the GreenLand.Domain.Entities.Hr.FacilityType enum member exactly -- the API returns Type.ToString(). */
export const FACILITY_TYPES = [
  { value: 1, name: 'Hospital', label: 'Hospital' },
  { value: 2, name: 'Clinic', label: 'Clinic' },
  { value: 3, name: 'Laboratory', label: 'Laboratory' },
  { value: 4, name: 'Pharmacy', label: 'Pharmacy' },
  { value: 5, name: 'RehabilitationCenter', label: 'Rehabilitation Center' },
  { value: 6, name: 'DiagnosticCenter', label: 'Diagnostic Center' },
  { value: 7, name: 'LongTermCareFacility', label: 'Long-Term Care Facility' },
  { value: 8, name: 'MedicalCenter', label: 'Medical Center' },
  { value: 99, name: 'Other', label: 'Other' },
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
}
