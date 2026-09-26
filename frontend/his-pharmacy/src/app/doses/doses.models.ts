import { MedicationAdministrationStatus } from '../queue/queue.models';

/** What pharmacy did about a dose the ward did not give (spec §25; HIS-094). */
export type DoseDispositionAction = 'Outstanding' | 'Returned' | 'Wasted' | 'Reversed' | 'NoActionNeeded';

/** One dose the ward did not give, as pharmacy sees it. */
export interface DoseDisposition {
  id: string;
  medicationAdministrationId: string;
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  mrn: string | null;
  wardId: string | null;
  wardName: string | null;
  medicationDisplay: string;
  scheduledAt: string;
  administrationStatus: MedicationAdministrationStatus;
  recordedAt: string;
  action: DoseDispositionAction;
  actionAt: string | null;
  pharmacyReturnId: string | null;
  notes: string | null;
  needsReconciliation: boolean;
}

/** The dose-level count behind a pharmacist's review of one order (spec §27). */
export interface DoseReconciliationSummary {
  pharmacyOrderId: string;
  totalDoses: number;
  givenCount: number;
  refusedOrMissedCount: number;
  outstandingCount: number;
  returnedCount: number;
  wastedCount: number;
  reversedCount: number;
  reviewThreshold: number;
  shouldReview: boolean;
}

export interface RecordDoseDispositionRequest {
  action: DoseDispositionAction;
  pharmacyReturnId?: string | null;
  reasonItemId?: string | null;
  notes?: string | null;
}

/**
 * How overdue a dose is, in whole hours. The worklist is ordered by the schedule, so the age is what
 * tells a pharmacist which rows have been sitting there since the morning round.
 */
export function hoursOverdue(scheduledAt: string, now: Date = new Date()): number {
  const scheduled = new Date(scheduledAt).getTime();
  if (Number.isNaN(scheduled)) {
    return 0;
  }

  return Math.max(0, Math.floor((now.getTime() - scheduled) / 3_600_000));
}

/**
 * A dose left unaccounted for past a shift is a different thing from one an hour old: the medicine
 * has gone home in a pocket or into a sharps bin, and nobody will remember which by tomorrow.
 */
export function overdueTone(hours: number): 'danger' | 'warn' | 'secondary' {
  if (hours >= 8) {
    return 'danger';
  }

  return hours >= 2 ? 'warn' : 'secondary';
}

/** The actions a pharmacist can record. Outstanding is where a dose starts, never a choice. */
export const DISPOSITION_ACTIONS: Exclude<DoseDispositionAction, 'Outstanding'>[] = [
  'Returned',
  'Wasted',
  'Reversed',
  'NoActionNeeded',
];

// ---- The first dose, and the doses nobody said anything about (spec §12; HIS-120, screens HIS-170) --

/** How far the first dose of a new order has got. The clock stops at `Administered`. */
export type FirstDoseStage =
  | 'AwaitingDispense'
  | 'AwaitingDelivery'
  | 'AwaitingAdministration'
  | 'Administered'
  | 'ClosedWithoutAdministration';

export interface FirstDoseItem {
  id: string;
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationDisplay: string;
  priority: string;
  stage: FirstDoseStage;
  /** Whether the delay is pharmacy's to fix or the ward's. The column exists so nobody has to guess. */
  isPharmacySide: boolean;
  verifiedAt: string;
  dispensedAt: string | null;
  deliveredAt: string | null;
  administeredAt: string | null;
  elapsedMinutes: number;
  slaMinutes: number | null;
  isSlaBreached: boolean;
  breachedAt: string | null;
  escalatedAt: string | null;
  resolvedAt: string | null;
  closureReason: string | null;
  wardId: string | null;
  wardName: string | null;
  bedLabel: string | null;
}

/**
 * One scheduled dose nobody has said anything about.
 *
 * <b>Deliberately not the same list as the reconciliation inbox above it.</b> That one holds doses the
 * ward <em>did</em> record an outcome for; this one is silence. The two have different remedies, and
 * merging them would hide the one that needs chasing behind the one that needs accounting.
 */
export interface MissedDoseItem {
  medicationAdministrationId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationOrderId: string;
  medicationName: string;
  dose: string | null;
  scheduledAt: string;
  minutesLate: number;
  pharmacyOrderId: string | null;
  /** A dose that is late AND whose medicine never arrived is pharmacy's problem first. */
  hasUndeliveredDispense: boolean;
  wardId: string | null;
  wardName: string | null;
  bedLabel: string | null;
}

/** Which list a deep link from an escalation should open on. */
export type DoseBoardList = 'reconcile' | 'firstDose' | 'missed';

export const DOSE_BOARD_LISTS: DoseBoardList[] = ['reconcile', 'firstDose', 'missed'];

export function doseBoardList(value: string | null): DoseBoardList {
  return DOSE_BOARD_LISTS.includes(value as DoseBoardList) ? (value as DoseBoardList) : 'reconcile';
}
