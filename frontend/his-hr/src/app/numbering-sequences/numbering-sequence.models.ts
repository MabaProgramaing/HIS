/** `value` must match the GreenLand.Domain.Entities.Hr.NumberingSequenceType enum member exactly -- used
 * when creating a sequence (`CreateNumberingSequenceRequest.sequenceType` is numeric). Reading a sequence
 * back returns `SequenceType` serialized as its string name (see `NumberingSequence.sequenceType`), so
 * display lookups must match on `name`, not `value`.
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
  sequenceType: string;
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
