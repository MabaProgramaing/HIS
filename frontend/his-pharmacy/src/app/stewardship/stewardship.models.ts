import { MedicationRoute } from '../queue/queue.models';

/** How restricted an antimicrobial is (spec §23). */
export type AntimicrobialRestrictionLevel =
  | 'NotAntimicrobial'
  | 'Unrestricted'
  | 'Monitored'
  | 'Restricted'
  | 'ApprovalRequired';

/** Why a course ended, as the programme counts it. */
export type AntimicrobialStopReason =
  | 'CourseCompleted'
  | 'DeEscalated'
  | 'Escalated'
  | 'SwitchedToOral'
  | 'InfectionExcluded'
  | 'AdverseReaction'
  | 'NoLongerApplicable';

/** One line of the stewardship round (spec §23; HIS-089). */
export interface StewardshipWorklistRow {
  pharmacyOrderId: string;
  courseId: string;
  patientId: string;
  patientName: string;
  mrn: string | null;
  wardId: string | null;
  wardName: string | null;
  medicationDisplay: string;
  medicationConceptId: string | null;
  antimicrobialLevel: AntimicrobialRestrictionLevel;
  route: MedicationRoute;
  startDate: string;
  daysOfTherapy: number;
  reviewDueDate: string;
  reviewDue: boolean;
  plannedDurationDays: number | null;
  durationExceeded: boolean;
  hasIndication: boolean;
  indicationItemId: string | null;
  indicationName: string | null;
  hasCultureResult: boolean;
  deEscalationOpportunity: boolean;
  intravenousToOralCandidate: boolean;
  oralEquivalentConceptId: string | null;
  oralEquivalentName: string | null;
  isAuthorized: boolean;
  requiresAuthorization: boolean;
}

export interface StewardshipAgentUse {
  medicationConceptId: string | null;
  medicationDisplay: string;
  antimicrobialLevel: AntimicrobialRestrictionLevel;
  daysOfTherapy: number;
  perThousandPatientDays: number;
}

export interface StewardshipDashboard {
  windowStart: string;
  windowEnd: string;
  patientDays: number;
  totalDaysOfTherapy: number;
  daysOfTherapyPerThousandPatientDays: number;
  courseCount: number;
  restrictedCourseCount: number;
  restrictedSharePercent: number;
  medianAuthorizationHours: number | null;
  authorizationCount: number;
  stewardshipInterventionCount: number;
  acceptedInterventionCount: number;
  interventionAcceptancePercent: number | null;
  byAgent: StewardshipAgentUse[];
}

export interface AntimicrobialPolicy {
  id: string | null;
  facilityId: string | null;
  authorizationThreshold: AntimicrobialRestrictionLevel;
  reviewIntervalDays: number;
  maxDurationDays: number;
  requireIndication: boolean;
  scopeSource: string;
}

export interface RecordAntimicrobialCourseRequest {
  pharmacyOrderId: string;
  indicationItemId?: string | null;
  cultureLaboratoryResultId?: string | null;
  plannedDurationDays?: number | null;
  startDate?: string | null;
  reviewDueDate?: string | null;
  notes?: string | null;
}

/**
 * The single thing worth saying about a line on a round, and nothing else. A row that flags four
 * concerns at once reads as noise; the one that is most actionable is the one a pharmacist acts on,
 * so the list says that one and lets the row's own columns carry the rest.
 */
export function primaryFlag(row: StewardshipWorklistRow): string | null {
  if (row.requiresAuthorization && !row.isAuthorized) {
    return 'unauthorized';
  }

  if (row.durationExceeded) {
    return 'durationExceeded';
  }

  if (row.deEscalationOpportunity) {
    return 'deEscalate';
  }

  if (row.intravenousToOralCandidate) {
    return 'ivToOral';
  }

  if (row.reviewDue) {
    return 'reviewDue';
  }

  if (!row.hasIndication) {
    return 'noIndication';
  }

  return null;
}

/** Red for an agent nobody approved, amber for the rest; a line with nothing to say stays quiet. */
export function flagTone(flag: string | null): 'danger' | 'warn' | 'secondary' {
  if (flag === 'unauthorized' || flag === 'durationExceeded') {
    return 'danger';
  }

  return flag ? 'warn' : 'secondary';
}
