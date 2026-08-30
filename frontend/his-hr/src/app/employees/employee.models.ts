/** `name` must match the GreenLand.Domain.Entities.Hr.Gender enum member exactly. */
export const GENDERS = [
  { value: 1, name: 'Male', label: 'Male' },
  { value: 2, name: 'Female', label: 'Female' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.EmployeeType enum member exactly. */
export const EMPLOYEE_TYPES = [
  { value: 1, name: 'FullTime', label: 'Full-Time' },
  { value: 2, name: 'PartTime', label: 'Part-Time' },
  { value: 3, name: 'Permanent', label: 'Permanent' },
  { value: 4, name: 'Temporary', label: 'Temporary' },
  { value: 5, name: 'FixedTerm', label: 'Fixed-Term' },
  { value: 6, name: 'Contractor', label: 'Contractor' },
  { value: 7, name: 'Consultant', label: 'Consultant' },
  { value: 8, name: 'Physician', label: 'Physician' },
  { value: 9, name: 'LocumPhysician', label: 'Locum Physician' },
  { value: 10, name: 'Resident', label: 'Resident' },
  { value: 11, name: 'Fellow', label: 'Fellow' },
  { value: 12, name: 'Intern', label: 'Intern' },
  { value: 13, name: 'Trainee', label: 'Trainee' },
  { value: 14, name: 'Student', label: 'Student' },
  { value: 15, name: 'Volunteer', label: 'Volunteer' },
  { value: 16, name: 'AgencyStaff', label: 'Agency Staff' },
  { value: 17, name: 'AgencyNurse', label: 'Agency Nurse' },
  { value: 18, name: 'OutsourcedWorker', label: 'Outsourced Worker' },
  { value: 19, name: 'SeasonalWorker', label: 'Seasonal Worker' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.EmploymentStatus enum member exactly.
 * `translationKey` maps to `employees.types.employmentStatuses.*` in the i18n catalogs (matching the
 * key builder already used by employee-list.page.ts). `label` is kept for consumers not yet converted. */
export const EMPLOYMENT_STATUSES = [
  { value: 1, name: 'Active', label: 'Active', translationKey: 'active' },
  { value: 2, name: 'OnLeave', label: 'On Leave', translationKey: 'onLeave' },
  { value: 3, name: 'Suspended', label: 'Suspended', translationKey: 'suspended' },
  { value: 4, name: 'Terminated', label: 'Terminated', translationKey: 'terminated' },
] as const;

export interface Employee {
  id: string;
  employeeNumber: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  fullName: string;
  arabicFullName: string | null;
  preferredName: string | null;
  gender: string;
  dateOfBirth: string;
  nationality: string | null;
  nationalId: string | null;
  passportNumber: string | null;
  maritalStatus: string | null;
  phoneNumber: string | null;
  mobileNumber: string | null;
  personalEmail: string | null;
  workEmail: string | null;
  addressLine: string | null;
  city: string | null;
  country: string | null;
  hireDate: string;
  originalHireDate: string;
  employeeType: string;
  employmentStatus: string;
  currentPositionId: string;
  currentPositionCode: string;
  currentJobName: string;
  currentManagerId: string | null;
  currentManagerName: string | null;
  fte: number;
  isActive: boolean;
  rehireOfEmployeeId: string | null;
  createdAt: string;
  appUserId: string | null;
}

export interface HireEmployeeRequest {
  employeeNumber: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  gender: number;
  dateOfBirth: string;
  hireDate: string;
  employeeType: number;
  positionId: string;
  fte: number;
  managerId: string | null;
  arabicFullName: string | null;
  preferredName: string | null;
  nationality: string | null;
  nationalId: string | null;
  passportNumber: string | null;
  maritalStatus: string | null;
  phoneNumber: string | null;
  mobileNumber: string | null;
  personalEmail: string | null;
  workEmail: string | null;
  addressLine: string | null;
  city: string | null;
  country: string | null;
}

/** `previousEmployeeId` is never client-editable in the UI -- it's fixed to the terminated employee record the Rehire action was opened from. */
export interface RehireEmployeeRequest {
  previousEmployeeId: string;
  employeeNumber: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  gender: number;
  dateOfBirth: string;
  hireDate: string;
  employeeType: number;
  positionId: string;
  fte: number;
  managerId: string | null;
  arabicFullName: string | null;
  preferredName: string | null;
  nationality: string | null;
  nationalId: string | null;
  passportNumber: string | null;
  maritalStatus: string | null;
  phoneNumber: string | null;
  mobileNumber: string | null;
  personalEmail: string | null;
  workEmail: string | null;
  addressLine: string | null;
  city: string | null;
  country: string | null;
  overrideIneligibility: boolean;
}

export interface UpdateEmployeePersonalInfoRequest {
  id: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  gender: number;
  dateOfBirth: string;
  arabicFullName: string | null;
  preferredName: string | null;
  nationality: string | null;
  nationalId: string | null;
  passportNumber: string | null;
  maritalStatus: string | null;
}

export interface UpdateEmployeeContactInfoRequest {
  id: string;
  phoneNumber: string | null;
  mobileNumber: string | null;
  personalEmail: string | null;
  workEmail: string | null;
  addressLine: string | null;
  city: string | null;
  country: string | null;
}

/** Excludes `Promotion` (value 0) -- the backend validator rejects it on transfer; use the promote-employee endpoint instead.
 * `translationKey` maps to `employees.types.transferChangeTypes.*` in the i18n catalogs. `label` is kept for backward
 * compatibility -- this const currently has no consumers outside employee-detail.page.ts, but do not remove it without checking. */
export const TRANSFER_CHANGE_TYPES = [
  { value: 1, label: 'Department Transfer', translationKey: 'departmentTransfer' },
  { value: 2, label: 'Facility Transfer', translationKey: 'facilityTransfer' },
  { value: 3, label: 'Unit Transfer', translationKey: 'unitTransfer' },
  { value: 4, label: 'Location Transfer', translationKey: 'locationTransfer' },
  { value: 5, label: 'Temporary Assignment', translationKey: 'temporaryAssignment' },
  { value: 6, label: 'Secondment', translationKey: 'secondment' },
  { value: 7, label: 'Acting Assignment', translationKey: 'actingAssignment' },
  { value: 8, label: 'Functional Transfer', translationKey: 'functionalTransfer' },
] as const;

export interface TransferEmployeeRequest {
  id: string;
  newPositionId: string;
  newManagerId: string | null;
  fte: number;
  effectiveDate: string;
  reason: string | null;
  changeType: number | null;
}

/** `gapReason` is null when `isCompliant` is true; otherwise "Missing" (never held one) or "Expired" (held one, but it lapsed). */
export interface CredentialComplianceItem {
  credentialCategory: string;
  isCompliant: boolean;
  gapReason: string | null;
  heldCredentialExpiryDate: string | null;
}

/** Surfaces the Business Rule Engine's "Credentialing.RequiredForJob" category (spec §101) -- an empty
 * `requiredCredentials` list means no rules are configured for this employee's job, a normal/compliant state. */
export interface EmployeeCredentialCompliance {
  employeeId: string;
  employeeName: string;
  jobCode: string;
  requiredCredentials: CredentialComplianceItem[];
}

/** Mirrors GreenLand.Application.Features.Hr.Employees.Queries.FindDuplicateEmployees.DuplicateEmployeeDto. */
export interface DuplicateEmployee {
  employeeId: string;
  employeeNumber: string;
  fullName: string;
  dateOfBirth: string;
  nationalId: string | null;
  phoneNumber: string | null;
  score: number;
  matchedOn: string[];
}
