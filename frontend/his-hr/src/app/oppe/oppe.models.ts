/** `name` must match the GreenLand.Domain.Entities.Hr.OppeResult enum member exactly.
 * `translationKey` maps to `oppe.results.*` in the i18n catalogs. */
export const OPPE_RESULTS = [
  { value: 1, name: 'Satisfactory', translationKey: 'satisfactory' },
  { value: 2, name: 'NeedsImprovement', translationKey: 'needsImprovement' },
  { value: 3, name: 'Unsatisfactory', translationKey: 'unsatisfactory' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.OppeStatus enum member exactly.
 * `translationKey` maps to `oppe.statuses.*` in the i18n catalogs. */
export const OPPE_STATUSES = [
  { name: 'InProgress', translationKey: 'inProgress' },
  { name: 'Completed', translationKey: 'completed' },
] as const;

export interface OppeEvaluation {
  id: string;
  employeeId: string;
  employeeName: string;
  periodStart: string;
  periodEnd: string;
  status: string;
  overallResult: string | null;
  reviewerId: string | null;
  reviewerName: string | null;
  reviewedAt: string | null;
  metricsSummary: string | null;
  notes: string | null;
  createdAt: string;
}
