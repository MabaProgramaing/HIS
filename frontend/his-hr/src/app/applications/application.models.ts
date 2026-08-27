/** `name` must match the GreenLand.Domain.Entities.Hr.ApplicationStage enum member exactly. */
export const APPLICATION_STAGES = [
  { value: 1, name: 'Applied', label: 'Applied' },
  { value: 2, name: 'Screening', label: 'Screening' },
  { value: 3, name: 'Shortlisted', label: 'Shortlisted' },
  { value: 4, name: 'HrInterview', label: 'HR Interview' },
  { value: 5, name: 'TechnicalInterview', label: 'Technical Interview' },
  { value: 6, name: 'DepartmentInterview', label: 'Department Interview' },
  { value: 7, name: 'ClinicalInterview', label: 'Clinical Interview' },
  { value: 8, name: 'Assessment', label: 'Assessment' },
  { value: 9, name: 'CredentialVerification', label: 'Credential Verification' },
  { value: 10, name: 'ReferenceCheck', label: 'Reference Check' },
  { value: 11, name: 'BackgroundCheck', label: 'Background Check' },
  { value: 12, name: 'MedicalExamination', label: 'Medical Examination' },
  { value: 13, name: 'OfferPending', label: 'Offer Pending' },
  { value: 14, name: 'OfferSent', label: 'Offer Sent' },
  { value: 15, name: 'Accepted', label: 'Accepted' },
  { value: 16, name: 'Rejected', label: 'Rejected' },
  { value: 17, name: 'Hired', label: 'Hired' },
] as const;

export interface JobApplication {
  id: string;
  applicationNumber: string;
  candidateId: string;
  candidateName: string;
  candidateNumber: string;
  requisitionId: string;
  requisitionNumber: string;
  stage: string;
  appliedAt: string;
  stageEnteredAt: string;
  rejectedAt: string | null;
  rejectionReason: string | null;
  hiredEmployeeId: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface ApplicationStageHistory {
  id: string;
  applicationId: string;
  fromStage: string | null;
  toStage: string;
  changedAt: string;
  changedBy: string | null;
  notes: string | null;
}

export interface ApplicationDetail {
  application: JobApplication;
  stageHistory: ApplicationStageHistory[];
}

export interface CandidateMatch {
  summary: string;
}

export interface ApplicationComparisonRow {
  applicationId: string;
  applicationNumber: string;
  candidateId: string;
  candidateName: string;
  stage: string;
  interviewCount: number;
  scorecardCount: number;
  averageTechnicalScore: number | null;
  averageBehavioralScore: number | null;
  averageClinicalScore: number | null;
  averageOverallScore: number | null;
  recommendCount: number;
  notRecommendCount: number;
}

export interface SourceEffectiveness {
  source: string;
  applicationCount: number;
  hireCount: number;
}

export interface RecruitmentAnalytics {
  averageTimeToFillDays: number | null;
  averageTimeToHireDays: number | null;
  totalApplications: number;
  totalHires: number;
  conversionRatePercent: number | null;
  offerAcceptanceRatePercent: number | null;
  sourceEffectiveness: SourceEffectiveness[];
}

export interface HireCandidateRequest {
  applicationId: string;
  employeeNumber: string;
  employeeType: number;
  hireDate: string;
  fte: number;
  managerId: string | null;
}
