/** `name` must match the GreenLand.Domain.Entities.Hr.ImmunityStatus enum member exactly -- the API returns the status as ToString().
 * `translationKey` maps to `vaccinations.immunityStatuses.*` in the i18n catalogs. */
export const IMMUNITY_STATUSES = [
  { value: 0, name: 'Pending', translationKey: 'pending' },
  { value: 1, name: 'Immune', translationKey: 'immune' },
  { value: 2, name: 'NotImmune', translationKey: 'notImmune' },
  { value: 3, name: 'Unknown', translationKey: 'unknown' },
] as const;

export interface VaccinationRecord {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  vaccineName: string;
  doseNumber: number;
  dateAdministered: string;
  administeredBy: string | null;
  batchLotNumber: string | null;
  titerResult: string | null;
  immunityStatus: string | null;
  boosterDueDate: string | null;
  notes: string | null;
  createdAt: string;
}

export interface CreateVaccinationRecordRequest {
  employeeId: string;
  vaccineName: string;
  doseNumber: number;
  dateAdministered: string;
  administeredBy: string | null;
  batchLotNumber: string | null;
  boosterDueDate: string | null;
  notes: string | null;
}
