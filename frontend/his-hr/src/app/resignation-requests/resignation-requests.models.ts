/** `name` must match GreenLand.Domain.Entities.Hr.ResignationRequestStatus enum member exactly -- the API returns
 * `ResignationRequestDto.status` as `Status.ToString()`. `translationKey` maps to `resignationRequests.statuses.*` in the i18n catalogs. */
export const RESIGNATION_REQUEST_STATUSES = [
  { value: 1, name: 'Submitted', translationKey: 'submitted' },
  { value: 2, name: 'Acknowledged', translationKey: 'acknowledged' },
  { value: 3, name: 'Rejected', translationKey: 'rejected' },
  { value: 4, name: 'Processed', translationKey: 'processed' },
] as const;

export interface ResignationRequest {
  id: string;
  employeeId: string;
  employeeName: string;
  requestedLastWorkingDate: string;
  reason: string | null;
  status: string;
  decisionComments: string | null;
  offboardingCaseId: string | null;
  createdAt: string;
}

export interface SubmitResignationRequestBody {
  requestedLastWorkingDate: string;
  reason: string | null;
}
