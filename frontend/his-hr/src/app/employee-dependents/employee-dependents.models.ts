/** `name` must match the GreenLand.Domain.Entities.Hr.DependentRelationship enum member exactly -- the API returns Relationship.ToString().
 * `translationKey` maps to `employeeDependents.relationshipTypes.*` in the i18n catalogs. */
export const DEPENDENT_RELATIONSHIPS = [
  { value: 0, name: 'Spouse', translationKey: 'spouse' },
  { value: 1, name: 'Child', translationKey: 'child' },
  { value: 2, name: 'Parent', translationKey: 'parent' },
  { value: 3, name: 'Other', translationKey: 'other' },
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
