/** `name` must match the GreenLand.Domain.Entities.Hr.CommitteeMemberRole enum member exactly. */
export const COMMITTEE_MEMBER_ROLES = [
  { value: 1, name: 'Chair', label: 'Chair' },
  { value: 2, name: 'Member', label: 'Member' },
  { value: 3, name: 'Secretary', label: 'Secretary' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CommitteeDecisionOutcome enum member exactly. */
export const COMMITTEE_DECISION_OUTCOMES = [
  { value: 1, name: 'Approved', label: 'Approved' },
  { value: 2, name: 'Rejected', label: 'Rejected' },
  { value: 3, name: 'Deferred', label: 'Deferred' },
  { value: 4, name: 'ConditionallyApproved', label: 'Conditionally Approved' },
] as const;

export const COMMITTEE_MEETING_STATUSES = ['Scheduled', 'Held', 'Cancelled'];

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
