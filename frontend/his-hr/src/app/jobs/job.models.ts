/** `name` must match the GreenLand.Domain.Entities.Hr.RiskClassification enum member exactly -- the API returns RiskClassification.ToString(). */
export const RISK_CLASSIFICATIONS = [
  { value: 0, name: 'NotApplicable', label: 'Not Applicable' },
  { value: 1, name: 'Low', label: 'Low' },
  { value: 2, name: 'Medium', label: 'Medium' },
  { value: 3, name: 'High', label: 'High' },
] as const;

export interface Job {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  jobFamilyId: string;
  jobFamilyName: string;
  jobGradeId: string | null;
  jobGradeName: string | null;
  jobFunction: string | null;
  jobCategory: string | null;
  jobLevel: string | null;
  careerLevel: string | null;
  description: string | null;
  responsibilities: string | null;
  requiredQualifications: string | null;
  requiredEducation: string | null;
  minimumExperienceYears: number | null;
  requiredSkills: string | null;
  workingConditions: string | null;
  physicalRequirements: string | null;
  riskClassification: string;
  isActive: boolean;
  createdAt: string;
}

export interface SaveJobRequest {
  name: string;
  jobFamilyId: string;
  jobGradeId: string | null;
  arabicName: string | null;
  jobFunction: string | null;
  jobCategory: string | null;
  jobLevel: string | null;
  careerLevel: string | null;
  description: string | null;
  responsibilities: string | null;
  requiredQualifications: string | null;
  requiredEducation: string | null;
  minimumExperienceYears: number | null;
  requiredSkills: string | null;
  workingConditions: string | null;
  physicalRequirements: string | null;
  riskClassification: number;
}

export interface CreateJobRequest extends SaveJobRequest {
  code: string;
}
