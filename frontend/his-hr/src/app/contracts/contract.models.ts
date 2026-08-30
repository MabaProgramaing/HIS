/** `name` must match the GreenLand.Domain.Entities.Hr.ContractType enum member exactly. `label` is a static
 * English fallback still relied on by unconverted consumers (e.g. applications/offer.models.ts); `translationKey`
 * maps to `contracts.types.*` in the i18n catalogs. */
export const CONTRACT_TYPES = [
  { value: 0, name: 'Permanent', label: 'Permanent', translationKey: 'permanent' },
  { value: 1, name: 'FixedTerm', label: 'Fixed-Term', translationKey: 'fixedTerm' },
  { value: 2, name: 'Temporary', label: 'Temporary', translationKey: 'temporary' },
  { value: 3, name: 'Consultancy', label: 'Consultancy', translationKey: 'consultancy' },
  { value: 4, name: 'PartTime', label: 'Part-Time', translationKey: 'partTime' },
  { value: 5, name: 'Training', label: 'Training', translationKey: 'training' },
  { value: 6, name: 'Locum', label: 'Locum', translationKey: 'locum' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ContractRevisionType enum member exactly.
 * `translationKey` maps to `contracts.revisionTypes.*` in the i18n catalogs. */
export const CONTRACT_REVISION_TYPES = [
  { value: 0, name: 'Renewal', translationKey: 'renewal' },
  { value: 1, name: 'Amendment', translationKey: 'amendment' },
  { value: 2, name: 'Replacement', translationKey: 'replacement' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ContractStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `contracts.statuses.*` in the i18n catalogs. */
export const CONTRACT_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Active', translationKey: 'active' },
  { name: 'Suspended', translationKey: 'suspended' },
  { name: 'Terminated', translationKey: 'terminated' },
  { name: 'Expired', translationKey: 'expired' },
  { name: 'Superseded', translationKey: 'superseded' },
] as const;

export interface Contract {
  id: string;
  contractNumber: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  positionId: string;
  positionCode: string;
  contractType: string;
  version: number;
  supersedesContractId: string | null;
  revisionType: string | null;
  startDate: string;
  endDate: string | null;
  probationMonths: number | null;
  noticePeriodDays: number | null;
  baseSalary: number | null;
  allowancesTotal: number | null;
  workHoursPerWeek: number | null;
  currency: string | null;
  clauses: string | null;
  status: string;
  employeeSignedAt: string | null;
  employeeSignedBy: string | null;
  hrSignedAt: string | null;
  hrSignedBy: string | null;
  terminationDate: string | null;
  terminationReason: string | null;
  createdAt: string;
}

export interface CreateContractRequest {
  contractNumber: string;
  employeeId: string;
  positionId: string;
  contractType: number;
  startDate: string;
  endDate: string | null;
  probationMonths: number | null;
  noticePeriodDays: number | null;
  baseSalary: number | null;
  allowancesTotal: number | null;
  workHoursPerWeek: number | null;
  clauses: string | null;
  currency: string | null;
}

export interface UpdateContractRequest {
  id: string;
  contractType: number;
  startDate: string;
  endDate: string | null;
  probationMonths: number | null;
  noticePeriodDays: number | null;
  baseSalary: number | null;
  allowancesTotal: number | null;
  workHoursPerWeek: number | null;
  clauses: string | null;
  currency: string | null;
}

export interface ReviseContractRequest {
  contractId: string;
  newContractNumber: string;
  revisionType: number;
  contractType: number;
  startDate: string;
  endDate: string | null;
  probationMonths: number | null;
  noticePeriodDays: number | null;
  baseSalary: number | null;
  allowancesTotal: number | null;
  workHoursPerWeek: number | null;
  clauses: string | null;
}
