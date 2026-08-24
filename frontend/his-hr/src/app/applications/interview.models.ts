/** `name` must match the GreenLand.Domain.Entities.Hr.InterviewType enum member exactly. */
export const INTERVIEW_TYPES = [
  { value: 1, name: 'Hr', label: 'HR' },
  { value: 2, name: 'Technical', label: 'Technical' },
  { value: 3, name: 'Department', label: 'Department' },
  { value: 4, name: 'Clinical', label: 'Clinical' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.InterviewRecommendation enum member exactly. */
export const INTERVIEW_RECOMMENDATIONS = [
  { value: 1, name: 'StronglyRecommend', label: 'Strongly Recommend' },
  { value: 2, name: 'Recommend', label: 'Recommend' },
  { value: 3, name: 'Neutral', label: 'Neutral' },
  { value: 4, name: 'NotRecommend', label: 'Not Recommend' },
  { value: 5, name: 'StronglyNotRecommend', label: 'Strongly Not Recommend' },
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
