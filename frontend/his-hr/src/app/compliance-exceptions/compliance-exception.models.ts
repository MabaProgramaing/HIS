export const COMPLIANCE_EXCEPTION_STATUSES = ['Active', 'Expired', 'Revoked'];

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
