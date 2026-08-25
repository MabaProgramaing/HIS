export const DEPENDENT_RELATIONSHIPS = [
  { value: 0, label: 'Spouse' },
  { value: 1, label: 'Child' },
  { value: 2, label: 'Parent' },
  { value: 3, label: 'Other' },
] as const;

export interface EmployeeDependent {
  id: string;
  employeeId: string;
  fullName: string;
  relationship: string;
  dateOfBirth: string | null;
  nationalId: string | null;
  isActive: boolean;
}

export interface CreateEmployeeDependentRequest {
  employeeId: string;
  fullName: string;
  relationship: number;
  dateOfBirth: string | null;
  nationalId: string | null;
}

export interface UpdateEmployeeDependentRequest {
  fullName: string;
  relationship: number;
  dateOfBirth: string | null;
  nationalId: string | null;
}
