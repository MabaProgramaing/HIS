/** `name` must match the GreenLand.Domain.Entities.Hr.GrievanceCategory enum member exactly -- the API returns Category.ToString().
 * `translationKey` maps to `grievances.categories.*` in the i18n catalogs. */
export const GRIEVANCE_CATEGORIES = [
  { value: 0, name: 'Harassment', translationKey: 'harassment' },
  { value: 1, name: 'Discrimination', translationKey: 'discrimination' },
  { value: 2, name: 'WorkplaceConflict', translationKey: 'workplaceConflict' },
  { value: 3, name: 'UnfairTreatment', translationKey: 'unfairTreatment' },
  { value: 4, name: 'Compensation', translationKey: 'compensation' },
  { value: 5, name: 'WorkingConditions', translationKey: 'workingConditions' },
  { value: 6, name: 'Other', translationKey: 'other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ConfidentialityLevel enum member exactly -- the API returns ConfidentialityLevel.ToString().
 * `translationKey` maps to `grievances.confidentialityLevels.*` in the i18n catalogs. */
export const CONFIDENTIALITY_LEVELS = [
  { value: 0, name: 'Public', translationKey: 'public' },
  { value: 1, name: 'Internal', translationKey: 'internal' },
  { value: 2, name: 'Confidential', translationKey: 'confidential' },
  { value: 3, name: 'Restricted', translationKey: 'restricted' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.GrievanceStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `grievances.statuses.*` in the i18n catalogs. */
export const GRIEVANCE_STATUSES = [
  { name: 'Filed', translationKey: 'filed' },
  { name: 'UnderReview', translationKey: 'underReview' },
  { name: 'Resolved', translationKey: 'resolved' },
  { name: 'Escalated', translationKey: 'escalated' },
  { name: 'Dismissed', translationKey: 'dismissed' },
] as const;

export interface Grievance {
  id: string;
  employeeId: string | null;
  employeeName: string | null;
  isAnonymous: boolean;
  againstEmployeeId: string | null;
  againstEmployeeName: string | null;
  category: string;
  description: string;
  filedDate: string;
  confidentialityLevel: string;
  investigatorId: string | null;
  investigatorName: string | null;
  slaDueDate: string | null;
  status: string;
  escalationReason: string | null;
  escalatedAt: string | null;
  resolutionOutcome: string | null;
  resolutionNotes: string | null;
  resolvedAt: string | null;
  dismissalReason: string | null;
  dismissedAt: string | null;
  isAppealed: boolean;
  appealReason: string | null;
  appealFiledAt: string | null;
  appealOutcome: string | null;
  appealResolvedAt: string | null;
  createdAt: string;
}

export interface GrievanceInvestigationNote {
  id: string;
  grievanceId: string;
  note: string;
  recordedBy: string;
  recordedAt: string;
  createdAt: string;
}

export interface CreateGrievanceRequest {
  employeeId: string | null;
  isAnonymous: boolean;
  againstEmployeeId: string | null;
  category: number;
  description: string;
  filedDate: string;
  confidentialityLevel: number;
}
