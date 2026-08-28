/** `value` matches GreenLand.Domain.Entities.Hr.ComplianceExceptionStatus.ToString() exactly, as returned by the API.
 * `translationKey` maps to `complianceExceptions.statuses.*` in the i18n catalogs. */
export const COMPLIANCE_EXCEPTION_STATUSES = [
  { value: 'Active', translationKey: 'active' },
  { value: 'Expired', translationKey: 'expired' },
  { value: 'Revoked', translationKey: 'revoked' },
] as const;

/** Looks up the `complianceExceptions.statuses.*` key for a raw Status.ToString() value returned by the API. */
export function complianceExceptionStatusTranslationKey(value: string): string {
  return COMPLIANCE_EXCEPTION_STATUSES.find((s) => s.value === value)?.translationKey ?? value;
}

export interface ComplianceException {
  id: string;
  requirement: string;
  reason: string;
  approverEmployeeId: string;
  approverEmployeeName: string;
  riskDescription: string | null;
  compensatingControl: string | null;
  startDate: string;
  expirationDate: string;
  status: string;
  revocationReason: string | null;
  revokedAt: string | null;
  createdAt: string;
}

export interface CreateComplianceExceptionRequest {
  requirement: string;
  reason: string;
  approverEmployeeId: string;
  riskDescription: string | null;
  compensatingControl: string | null;
  startDate: string;
  expirationDate: string;
}
