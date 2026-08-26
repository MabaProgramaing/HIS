/** `value` must match the GreenLand.Domain.Entities.Hr.NumberingSequenceType enum member exactly -- the API returns SequenceType as its raw numeric value (no string conversion). */
export const NUMBERING_SEQUENCE_TYPES = [
  { value: 0, name: 'EmployeeNumber', label: 'Employee Number' },
  { value: 1, name: 'RequisitionNumber', label: 'Requisition Number' },
  { value: 2, name: 'PayrollBatchNumber', label: 'Payroll Batch Number' },
] as const;

export interface NumberingSequence {
  id: string;
  facilityId: string | null;
  facilityName: string | null;
  sequenceType: number;
  prefix: string;
  nextValue: number;
  padding: number;
  isActive: boolean;
  createdAt: string;
}

export interface CreateNumberingSequenceRequest {
  facilityId: string | null;
  sequenceType: number;
  prefix: string;
  padding: number;
  startingValue: number;
}
