/** Matches GreenLand.Application.Features.Hr.Calendar.HrCalendarEventCategory exactly. */
export const HR_CALENDAR_CATEGORIES = [
  { value: 'PublicHoliday', label: 'Public Holiday' },
  { value: 'PayrollPeriod', label: 'Payroll Period' },
  { value: 'RosterPeriod', label: 'Roster Period' },
  { value: 'Training', label: 'Training' },
  { value: 'Interview', label: 'Interview' },
  { value: 'ContractExpiration', label: 'Contract Expiration' },
  { value: 'CredentialExpiration', label: 'Credential Expiration' },
  { value: 'PerformanceCycle', label: 'Performance Cycle' },
  { value: 'ProbationReview', label: 'Probation Review' },
] as const;

export type HrCalendarEventCategory = (typeof HR_CALENDAR_CATEGORIES)[number]['value'];

/** Mirrors GreenLand.Application.Features.Hr.Calendar.DTOs.HrCalendarEventDto. */
export interface HrCalendarEvent {
  date: string;
  endDate: string | null;
  category: string;
  title: string;
  referenceEntityType: string;
  referenceEntityId: string;
  facilityId: string | null;
}
