export type PregnancyStatus = 'Active' | 'Delivered' | 'MiscarriedOrLost' | 'Terminated';

export interface PregnancyRecord {
  id: string;
  patientId: string;
  lastMenstrualPeriodDate: string | null;
  estimatedDueDate: string;
  gravidity: number;
  parity: number;
  status: PregnancyStatus;
  concludedDate: string | null;
  outcome: string | null;
  notes: string | null;
  createdAt: string;
}

export interface CreatePregnancyRecordRequest {
  patientId: string;
  estimatedDueDate: string;
  gravidity: number;
  parity: number;
  lastMenstrualPeriodDate: string | null;
  notes: string | null;
}

export const PREGNANCY_CONCLUDE_STATUS_OPTIONS: PregnancyStatus[] = ['Delivered', 'MiscarriedOrLost', 'Terminated'];
