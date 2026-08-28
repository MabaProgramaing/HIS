/** `name` must match the GreenLand.Domain.Entities.Hr.JobDescriptionStatus enum member exactly.
 * `translationKey` maps to `jobDescriptions.statuses.*` in the i18n catalogs. */
export const JOB_DESCRIPTION_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Active', translationKey: 'active' },
  { name: 'Superseded', translationKey: 'superseded' },
] as const;

export interface JobDescription {
  id: string;
  jobId: string;
  jobName: string;
  version: number;
  supersedesJobDescriptionId: string | null;
  purpose: string;
  duties: string | null;
  responsibilities: string | null;
  authorities: string | null;
  reportingRelationships: string | null;
  requiredEducation: string | null;
  requiredExperience: string | null;
  requiredSkills: string | null;
  requiredCertifications: string | null;
  requiredLicenses: string | null;
  requiredCompetencies: string | null;
  kpis: string | null;
  physicalRequirements: string | null;
  workingConditions: string | null;
  riskExposure: string | null;
  status: string;
  createdAt: string;
}

export interface JobDescriptionAcknowledgement {
  id: string;
  jobDescriptionId: string;
  employeeId: string;
  employeeName: string;
  signedBy: string;
  acknowledgedAt: string;
}

export interface CreateJobDescriptionRequest {
  jobId: string;
  purpose: string;
  duties: string | null;
  responsibilities: string | null;
  authorities: string | null;
  reportingRelationships: string | null;
  requiredEducation: string | null;
  requiredExperience: string | null;
  requiredSkills: string | null;
  requiredCertifications: string | null;
  requiredLicenses: string | null;
  requiredCompetencies: string | null;
  kpis: string | null;
  physicalRequirements: string | null;
  workingConditions: string | null;
  riskExposure: string | null;
}

export type JobDescriptionDraft = Omit<CreateJobDescriptionRequest, 'jobId'>;
