/** `name` must match the GreenLand.Domain.Entities.Hr.InterviewType enum member exactly.
 * `translationKey` maps to `applications.interviewTypes.*` in the i18n catalogs. */
export const INTERVIEW_TYPES = [
  { value: 1, name: 'Hr', translationKey: 'hr' },
  { value: 2, name: 'Technical', translationKey: 'technical' },
  { value: 3, name: 'Department', translationKey: 'department' },
  { value: 4, name: 'Clinical', translationKey: 'clinical' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.InterviewRecommendation enum member exactly.
 * `translationKey` maps to `applications.interviewRecommendations.*` in the i18n catalogs. */
export const INTERVIEW_RECOMMENDATIONS = [
  { value: 1, name: 'StronglyRecommend', translationKey: 'stronglyRecommend' },
  { value: 2, name: 'Recommend', translationKey: 'recommend' },
  { value: 3, name: 'Neutral', translationKey: 'neutral' },
  { value: 4, name: 'NotRecommend', translationKey: 'notRecommend' },
  { value: 5, name: 'StronglyNotRecommend', translationKey: 'stronglyNotRecommend' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.InterviewStatus enum member exactly -- the API returns
 * Status.ToString(). `translationKey` maps to `applications.interviewStatuses.*` in the i18n catalogs. */
export const INTERVIEW_STATUSES = [
  { value: 1, name: 'Scheduled', translationKey: 'scheduled' },
  { value: 2, name: 'Completed', translationKey: 'completed' },
  { value: 3, name: 'Cancelled', translationKey: 'cancelled' },
  { value: 4, name: 'NoShow', translationKey: 'noShow' },
  { value: 5, name: 'Rescheduled', translationKey: 'rescheduled' },
] as const;

export interface InterviewPanelMember {
  id: string;
  interviewId: string;
  employeeId: string;
  employeeName: string;
  isLead: boolean;
  conflictOfInterestDeclared: boolean;
  conflictOfInterestNotes: string | null;
}

export interface InterviewScorecard {
  id: string;
  interviewId: string;
  employeeId: string;
  employeeName: string;
  technicalScore: number | null;
  behavioralScore: number | null;
  clinicalScore: number | null;
  overallScore: number | null;
  comments: string | null;
  recommendation: string;
  submittedAt: string;
}

export interface Interview {
  id: string;
  applicationId: string;
  interviewType: string;
  scheduledAt: string;
  durationMinutes: number;
  location: string | null;
  videoLink: string | null;
  status: string;
  notes: string | null;
  createdAt: string;
  panelMembers: InterviewPanelMember[];
  scorecards: InterviewScorecard[];
}

export interface PanelMemberInput {
  employeeId: string;
  isLead: boolean;
  conflictOfInterestDeclared: boolean;
  conflictOfInterestNotes: string | null;
}

export interface ScheduleInterviewRequest {
  applicationId: string;
  interviewType: number;
  scheduledAt: string;
  durationMinutes: number;
  location: string | null;
  videoLink: string | null;
  notes: string | null;
  panelMembers: PanelMemberInput[];
}

export interface SubmitScorecardRequest {
  interviewId: string;
  employeeId: string;
  technicalScore: number | null;
  behavioralScore: number | null;
  clinicalScore: number | null;
  overallScore: number | null;
  comments: string | null;
  recommendation: number;
}
