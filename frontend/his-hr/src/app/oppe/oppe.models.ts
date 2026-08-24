/** `name` must match the GreenLand.Domain.Entities.Hr.OppeResult enum member exactly. */
export const OPPE_RESULTS = [
  { value: 1, name: 'Satisfactory', label: 'Satisfactory' },
  { value: 2, name: 'NeedsImprovement', label: 'Needs Improvement' },
  { value: 3, name: 'Unsatisfactory', label: 'Unsatisfactory' },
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
