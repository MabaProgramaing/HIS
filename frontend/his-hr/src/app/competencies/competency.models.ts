/** `name` must match the GreenLand.Domain.Entities.Hr.CompetencyType enum member exactly.
 * `translationKey` maps to `competencies.types.*` in the i18n catalogs. */
export const COMPETENCY_TYPES = [
  { value: 1, name: 'Clinical', translationKey: 'clinical' },
  { value: 2, name: 'Technical', translationKey: 'technical' },
  { value: 3, name: 'Behavioral', translationKey: 'behavioral' },
  { value: 4, name: 'Leadership', translationKey: 'leadership' },
  { value: 5, name: 'Administrative', translationKey: 'administrative' },
  { value: 6, name: 'Safety', translationKey: 'safety' },
  { value: 7, name: 'Regulatory', translationKey: 'regulatory' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CompetencyAssessmentResult enum member exactly.
 * This is the same backend enum used by `EmployeeCompetency.Status`, so `translationKey` maps to the
 * shared `careerDevelopment.competencyStatuses.*` namespace rather than duplicating it here. */
export const COMPETENCY_ASSESSMENT_RESULTS = [
  { value: 1, name: 'NotAssessed', translationKey: 'notAssessed' },
  { value: 2, name: 'InTraining', translationKey: 'inTraining' },
  { value: 3, name: 'Competent', translationKey: 'competent' },
  { value: 4, name: 'NeedsImprovement', translationKey: 'needsImprovement' },
  { value: 5, name: 'Failed', translationKey: 'failed' },
  { value: 6, name: 'Expired', translationKey: 'expired' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CompetencyLevel enum member exactly.
 * `translationKey` maps to `competencies.levels.*` in the i18n catalogs. */
export const COMPETENCY_LEVELS = [
  { value: 1, name: 'Novice', translationKey: 'novice' },
  { value: 2, name: 'Intermediate', translationKey: 'intermediate' },
  { value: 3, name: 'Expert', translationKey: 'expert' },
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
  requiredLevel: string;
}

export interface EmployeeCompetency {
  id: string;
  employeeId: string;
  competencyId: string;
  competencyName: string;
  competencyType: string;
  status: string;
  achievedLevel: string | null;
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
  level: string;
  evidence: string | null;
  expiryDate: string | null;
  reassessmentDate: string | null;
}
