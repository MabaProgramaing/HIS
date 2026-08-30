/** `name` must match the GreenLand.Domain.Entities.Hr.ApplicationStage enum member exactly.
 * `translationKey` maps to `applications.stages.*` in the i18n catalogs. */
export const APPLICATION_STAGES = [
  { value: 1, name: 'Applied', translationKey: 'applied' },
  { value: 2, name: 'Screening', translationKey: 'screening' },
  { value: 3, name: 'Shortlisted', translationKey: 'shortlisted' },
  { value: 4, name: 'HrInterview', translationKey: 'hrInterview' },
  { value: 5, name: 'TechnicalInterview', translationKey: 'technicalInterview' },
  { value: 6, name: 'DepartmentInterview', translationKey: 'departmentInterview' },
  { value: 7, name: 'ClinicalInterview', translationKey: 'clinicalInterview' },
  { value: 8, name: 'Assessment', translationKey: 'assessment' },
  { value: 9, name: 'CredentialVerification', translationKey: 'credentialVerification' },
  { value: 10, name: 'ReferenceCheck', translationKey: 'referenceCheck' },
  { value: 11, name: 'BackgroundCheck', translationKey: 'backgroundCheck' },
  { value: 12, name: 'MedicalExamination', translationKey: 'medicalExamination' },
  { value: 13, name: 'OfferPending', translationKey: 'offerPending' },
  { value: 14, name: 'OfferSent', translationKey: 'offerSent' },
  { value: 15, name: 'Accepted', translationKey: 'accepted' },
  { value: 16, name: 'Rejected', translationKey: 'rejected' },
  { value: 17, name: 'Hired', translationKey: 'hired' },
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
