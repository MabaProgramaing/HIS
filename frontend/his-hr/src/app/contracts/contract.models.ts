/** `name` must match the GreenLand.Domain.Entities.Hr.ContractType enum member exactly. */
export const CONTRACT_TYPES = [
  { value: 0, name: 'Permanent', label: 'Permanent' },
  { value: 1, name: 'FixedTerm', label: 'Fixed-Term' },
  { value: 2, name: 'Temporary', label: 'Temporary' },
  { value: 3, name: 'Consultancy', label: 'Consultancy' },
  { value: 4, name: 'PartTime', label: 'Part-Time' },
  { value: 5, name: 'Training', label: 'Training' },
  { value: 6, name: 'Locum', label: 'Locum' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ContractRevisionType enum member exactly. */
export const CONTRACT_REVISION_TYPES = [
  { value: 0, name: 'Renewal', label: 'Renewal' },
  { value: 1, name: 'Amendment', label: 'Amendment' },
  { value: 2, name: 'Replacement', label: 'Replacement' },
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
