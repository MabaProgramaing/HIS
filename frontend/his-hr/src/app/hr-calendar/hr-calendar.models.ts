/** Matches GreenLand.Application.Features.Hr.Calendar.HrCalendarEventCategory exactly.
 * `translationKey` maps to `hrCalendar.categories.*` in the i18n catalogs. */
export const HR_CALENDAR_CATEGORIES = [
  { value: 'PublicHoliday', translationKey: 'publicHoliday' },
  { value: 'PayrollPeriod', translationKey: 'payrollPeriod' },
  { value: 'RosterPeriod', translationKey: 'rosterPeriod' },
  { value: 'Training', translationKey: 'training' },
  { value: 'Interview', translationKey: 'interview' },
  { value: 'ContractExpiration', translationKey: 'contractExpiration' },
  { value: 'CredentialExpiration', translationKey: 'credentialExpiration' },
  { value: 'PerformanceCycle', translationKey: 'performanceCycle' },
  { value: 'ProbationReview', translationKey: 'probationReview' },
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
