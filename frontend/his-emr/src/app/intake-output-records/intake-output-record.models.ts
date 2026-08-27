export type IntakeOutputType = 'Intake' | 'Output';

export interface IntakeOutputRecord {
  id: string;
  patientId: string;
  encounterId: string;
  type: IntakeOutputType;
  category: string;
  amountMl: number;
  recordedAt: string;
  recordedBy: string;
  notes: string | null;
}

export interface RecordIntakeOutputRequest {
  patientId: string;
  encounterId: string;
  type: IntakeOutputType;
  category: string | null;
  amountMl: number;
  notes: string | null;
  categoryItemId?: string | null;
}

export interface IntakeOutputTotals {
  totalIntakeMl: number;
  totalOutputMl: number;
  netBalanceMl: number;
}

export const INTAKE_CATEGORY_OPTIONS = ['Oral', 'IV', 'Enteral', 'Other'];
export const OUTPUT_CATEGORY_OPTIONS = ['Urine', 'Drain', 'Stool', 'Vomit', 'Other'];
