/** `name` must match the GreenLand.Domain.Entities.Hr.CommitteeMemberRole enum member exactly.
 * `translationKey` maps to `committees.memberRoles.*` in the i18n catalogs. */
export const COMMITTEE_MEMBER_ROLES = [
  { value: 1, name: 'Chair', translationKey: 'chair' },
  { value: 2, name: 'Member', translationKey: 'member' },
  { value: 3, name: 'Secretary', translationKey: 'secretary' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CommitteeDecisionOutcome enum member exactly.
 * `translationKey` maps to `committees.decisionOutcomes.*` in the i18n catalogs. */
export const COMMITTEE_DECISION_OUTCOMES = [
  { value: 1, name: 'Approved', translationKey: 'approved' },
  { value: 2, name: 'Rejected', translationKey: 'rejected' },
  { value: 3, name: 'Deferred', translationKey: 'deferred' },
  { value: 4, name: 'ConditionallyApproved', translationKey: 'conditionallyApproved' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CommitteeMeetingStatus enum member exactly.
 * `translationKey` maps to `committees.meetingStatuses.*` in the i18n catalogs. */
export const COMMITTEE_MEETING_STATUSES = [
  { value: 1, name: 'Scheduled', translationKey: 'scheduled' },
  { value: 2, name: 'Held', translationKey: 'held' },
  { value: 3, name: 'Cancelled', translationKey: 'cancelled' },
] as const;

export interface Committee {
  id: string;
  name: string;
  description: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CommitteeMember {
  id: string;
  committeeId: string;
  employeeId: string;
  employeeName: string;
  role: string;
  isActive: boolean;
  createdAt: string;
}

export interface CommitteeDetail {
  committee: Committee;
  members: CommitteeMember[];
}

export interface CommitteeMeeting {
  id: string;
  committeeId: string;
  committeeName: string;
  scheduledAt: string;
  status: string;
  quorumRequired: number;
  attendeeCount: number;
  isQuorumMet: boolean;
  createdAt: string;
}

export interface CommitteeMeetingAttendee {
  id: string;
  employeeId: string;
  employeeName: string;
  recordedAt: string;
}

export interface CommitteeMeetingDetail {
  meeting: CommitteeMeeting;
  attendees: CommitteeMeetingAttendee[];
}

export interface CommitteeDecision {
  id: string;
  committeeMeetingId: string;
  caseReferenceType: string;
  caseReferenceId: string;
  decisionSummary: string;
  decisionOutcome: string;
  decidedAt: string;
  recordedByEmployeeId: string;
  recordedByEmployeeName: string;
}

export interface CreateCommitteeRequest {
  name: string;
  description: string | null;
}

export interface AddCommitteeMemberRequest {
  committeeId: string;
  employeeId: string;
  role: number;
}

export interface ScheduleCommitteeMeetingRequest {
  committeeId: string;
  scheduledAt: string;
  quorumRequired: number;
}

export interface RecordCommitteeDecisionRequest {
  caseReferenceType: string;
  caseReferenceId: string;
  decisionSummary: string;
  decisionOutcome: number;
  recordedByEmployeeId: string;
}
