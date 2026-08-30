import { GENDERS } from '../employees/employee.models';

export { GENDERS };

/** `name` must match the GreenLand.Domain.Entities.Hr.RecruitmentSource enum member exactly.
 * `translationKey` maps to `candidates.sources.*` in the i18n catalogs. */
export const RECRUITMENT_SOURCES = [
  { value: 1, name: 'JobBoard', translationKey: 'jobBoard' },
  { value: 2, name: 'Referral', translationKey: 'referral' },
  { value: 3, name: 'Agency', translationKey: 'agency' },
  { value: 4, name: 'Website', translationKey: 'website' },
  { value: 5, name: 'SocialMedia', translationKey: 'socialMedia' },
  { value: 6, name: 'CareerFair', translationKey: 'careerFair' },
  { value: 7, name: 'WalkIn', translationKey: 'walkIn' },
  { value: 8, name: 'Rehire', translationKey: 'rehire' },
  { value: 9, name: 'Other', translationKey: 'other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CandidateDocumentType enum member exactly.
 * `translationKey` maps to `candidates.documentTypes.*` in the i18n catalogs. */
export const CANDIDATE_DOCUMENT_TYPES = [
  { value: 1, name: 'Cv', translationKey: 'cv' },
  { value: 2, name: 'Certificate', translationKey: 'certificate' },
  { value: 3, name: 'License', translationKey: 'license' },
  { value: 4, name: 'IdDocument', translationKey: 'idDocument' },
  { value: 5, name: 'Photo', translationKey: 'photo' },
  { value: 6, name: 'Other', translationKey: 'other' },
] as const;

export interface Candidate {
  id: string;
  candidateNumber: string;
  firstName: string;
  lastName: string;
  middleName: string | null;
  fullName: string;
  email: string;
  phone: string | null;
  dateOfBirth: string | null;
  gender: string | null;
  nationality: string | null;
  nationalId: string | null;
  passportNumber: string | null;
  currentEmployer: string | null;
  currentJobTitle: string | null;
  currentSalary: number | null;
  expectedSalary: number | null;
  noticePeriodDays: number | null;
  availabilityDate: string | null;
  specialty: string | null;
  skillsSummary: string | null;
  licensesSummary: string | null;
  certificationsSummary: string | null;
  recruitmentSource: string;
  referredByEmployeeId: string | null;
  referredByEmployeeName: string | null;
  notes: string | null;
  isBlacklisted: boolean;
  blacklistReason: string | null;
  consentGivenAt: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CandidateEducation {
  id: string;
  candidateId: string;
  institution: string;
  degree: string;
  fieldOfStudy: string | null;
  startYear: number | null;
  endYear: number | null;
  gradeOrGpa: string | null;
}

export interface CandidateEmploymentHistory {
  id: string;
  candidateId: string;
  employerName: string;
  jobTitle: string;
  startDate: string;
  endDate: string | null;
  isCurrent: boolean;
  responsibilities: string | null;
}

export interface CandidateDocument {
  id: string;
  candidateId: string;
  documentType: string;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  sha256Hash: string;
  createdAt: string;
}

export interface CandidateDetail {
  candidate: Candidate;
  education: CandidateEducation[];
  employmentHistory: CandidateEmploymentHistory[];
  documents: CandidateDocument[];
}

export interface CandidateProfileFields {
  firstName: string;
  lastName: string;
  middleName: string | null;
  email: string;
  phone: string | null;
  dateOfBirth: string | null;
  gender: number | null;
  nationality: string | null;
  nationalId: string | null;
  passportNumber: string | null;
  currentEmployer: string | null;
  currentJobTitle: string | null;
  currentSalary: number | null;
  expectedSalary: number | null;
  noticePeriodDays: number | null;
  availabilityDate: string | null;
  specialty: string | null;
  skillsSummary: string | null;
  licensesSummary: string | null;
  certificationsSummary: string | null;
  notes: string | null;
}

/** RecruitmentSource/ReferredByEmployeeId are set once at creation only -- Candidate.UpdateProfile does not touch them. */
export interface CreateCandidateRequest extends CandidateProfileFields {
  recruitmentSource: number;
  referredByEmployeeId: string | null;
}

export interface UpdateCandidateRequest extends CandidateProfileFields {
  id: string;
}

/** Mirrors GreenLand.Application.Features.Hr.Candidates.Queries.FindDuplicateCandidates.DuplicateCandidateDto. */
export interface DuplicateCandidate {
  candidateId: string;
  candidateNumber: string;
  fullName: string;
  dateOfBirth: string | null;
  nationalId: string | null;
  phone: string | null;
  score: number;
  matchedOn: string[];
}
