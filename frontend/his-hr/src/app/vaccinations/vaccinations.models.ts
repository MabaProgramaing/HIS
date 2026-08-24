export const IMMUNITY_STATUSES = [
  { value: 0, label: 'Pending' },
  { value: 1, label: 'Immune' },
  { value: 2, label: 'Not Immune' },
  { value: 3, label: 'Unknown' },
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
