/** `value` must match the GreenLand.Domain.Entities.Hr.NumberingSequenceType enum member exactly -- the API returns SequenceType as its raw numeric value (no string conversion).
 * `translationKey` maps to `multiHospitalSettings.sequences.types.*` in the i18n catalogs. */
export const NUMBERING_SEQUENCE_TYPES = [
  { value: 0, name: 'EmployeeNumber', translationKey: 'employeeNumber' },
  { value: 1, name: 'RequisitionNumber', translationKey: 'requisitionNumber' },
  { value: 2, name: 'PayrollBatchNumber', translationKey: 'payrollBatchNumber' },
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
