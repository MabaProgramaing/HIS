/**
 * How far pharmacy has got with a patient's take-home medicines (spec §30; HIS-095).
 *
 * `PartiallyReady` is the value most systems do not have, and it is the one that matters: three of
 * four medicines bagged is not ready, and reporting it as ready is how a patient goes home without
 * their anticoagulant.
 */
export type DischargeMedicationStatus = 'NotStarted' | 'InProgress' | 'PartiallyReady' | 'Ready';

export interface DischargeLine {
  id: string;
  medicationOrderId: string | null;
  pharmacyOrderId: string | null;
  medicationDisplay: string;
  quantityToSupply: number;
  daysSupply: number | null;
  isSupplied: boolean;
  suppliedAt: string | null;
  dispenseId: string | null;
  counselingRecordId: string | null;
  labelPrintedAt: string | null;
  notes: string | null;
}

export interface DischargePlan {
  id: string;
  patientId: string;
  patientName: string;
  mrn: string | null;
  encounterId: string;
  wardId: string | null;
  wardName: string | null;
  dischargeSummaryId: string | null;
  status: DischargeMedicationStatus;
  startedAt: string;
  readyAt: string | null;
  lineCount: number;
  suppliedCount: number;
  allowsDischarge: boolean;
  notes: string | null;
  lines: DischargeLine[];
}

export interface AddDischargeLineRequest {
  medicationDisplay: string;
  quantityToSupply: number;
  daysSupply?: number | null;
  medicationOrderId?: string | null;
  pharmacyOrderId?: string | null;
}

/** Only Ready lets a ward send the patient home; everything else is a reason to wait. */
export function statusTone(status: DischargeMedicationStatus): 'success' | 'warn' | 'danger' | 'secondary' {
  switch (status) {
    case 'Ready':
      return 'success';
    case 'PartiallyReady':
      return 'warn';
    case 'InProgress':
      return 'secondary';
    default:
      return 'danger';
  }
}

/** "3 of 4" is what a ward can plan around; "not ready" only makes them ring. */
export function progressLabel(plan: DischargePlan): string {
  return `${plan.suppliedCount} / ${plan.lineCount}`;
}

/** How long the discharge has been waiting on pharmacy, in whole hours. */
export function hoursWaiting(startedAt: string, now: Date = new Date()): number {
  const started = new Date(startedAt).getTime();
  if (Number.isNaN(started)) {
    return 0;
  }

  return Math.max(0, Math.floor((now.getTime() - started) / 3_600_000));
}
