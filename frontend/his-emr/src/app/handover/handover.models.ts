export type NursingShift = 'Morning' | 'Evening' | 'Night';

export interface NursingHandover {
  id: string;
  patientId: string;
  admissionId: string | null;
  encounterId: string | null;
  wardId: string | null;
  shiftDate: string;
  shift: NursingShift;
  situation: string;
  background: string | null;
  assessment: string | null;
  recommendation: string | null;
  watchItems: string | null;
  outgoingNurseId: string;
  outgoingNurseName: string | null;
  recordedAt: string;
  acknowledgedBy: string | null;
  acknowledgedByName: string | null;
  acknowledgedAt: string | null;
}

/** One bed on the handover round, with the live safety counts rather than what anyone remembered to type. */
export interface HandoverBoardItem {
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  admissionId: string;
  wardId: string;
  wardName: string;
  roomCode: string;
  bedCode: string;
  admittedAt: string;
  admittingDiagnosis: string | null;
  activeAlertCount: number;
  activeAllergyCount: number;
  unacknowledgedCriticalResultCount: number;
  openOrderCount: number;
  dueMedicationCount: number;
  handover: NursingHandover | null;
}

export interface RecordHandoverRequest {
  patientId: string;
  shiftDate: string;
  shift: NursingShift;
  situation: string;
  admissionId: string | null;
  encounterId: string | null;
  wardId: string | null;
  background: string | null;
  assessment: string | null;
  recommendation: string | null;
  watchItems: string | null;
}

export const NURSING_SHIFT_OPTIONS: NursingShift[] = ['Morning', 'Evening', 'Night'];

/** The shift a nurse standing at the board right now is most likely handing over. */
export function currentShift(date: Date): NursingShift {
  const hour = date.getHours();

  if (hour < 14) {
    return 'Morning';
  }

  return hour < 22 ? 'Evening' : 'Night';
}
