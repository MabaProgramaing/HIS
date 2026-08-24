/** `name` must match the GreenLand.Domain.Entities.Hr.CompetencyType enum member exactly. */
export const COMPETENCY_TYPES = [
  { value: 1, name: 'Clinical', label: 'Clinical' },
  { value: 2, name: 'Technical', label: 'Technical' },
  { value: 3, name: 'Behavioral', label: 'Behavioral' },
  { value: 4, name: 'Leadership', label: 'Leadership' },
  { value: 5, name: 'Administrative', label: 'Administrative' },
  { value: 6, name: 'Safety', label: 'Safety' },
  { value: 7, name: 'Regulatory', label: 'Regulatory' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CompetencyAssessmentResult enum member exactly. */
export const COMPETENCY_ASSESSMENT_RESULTS = [
  { value: 1, name: 'NotAssessed', label: 'Not Assessed' },
  { value: 2, name: 'InTraining', label: 'In Training' },
  { value: 3, name: 'Competent', label: 'Competent' },
  { value: 4, name: 'NeedsImprovement', label: 'Needs Improvement' },
  { value: 5, name: 'Failed', label: 'Failed' },
  { value: 6, name: 'Expired', label: 'Expired' },
] as const;

export interface Competency {
  id: string;
  code: string;
  name: string;
  description: string | null;
  type: string;
  isActive: boolean;
}

export interface PositionCompetency {
  id: string;
  positionId: string;
  competencyId: string;
  competencyName: string;
  competencyType: string;
  isMandatory: boolean;
}

export interface EmployeeCompetency {
  id: string;
  employeeId: string;
  competencyId: string;
  competencyName: string;
  competencyType: string;
  status: string;
  lastAssessedAt: string | null;
  expiryDate: string | null;
  reassessmentDate: string | null;
}

export interface CompetencyAssessment {
  id: string;
  employeeId: string;
  competencyId: string;
  competencyName: string;
  assessorId: string;
  assessorName: string;
  assessmentDate: string;
  assessmentMethod: string | null;
  score: number | null;
  result: string;
  evidence: string | null;
  expiryDate: string | null;
  reassessmentDate: string | null;
}
