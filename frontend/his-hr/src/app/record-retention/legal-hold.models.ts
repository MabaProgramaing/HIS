export interface LegalHold {
  id: string;
  employeeId: string;
  employeeName: string;
  reason: string;
  caseReference: string | null;
  placedByUserId: string;
  placedAt: string;
  liftedByUserId: string | null;
  liftedAt: string | null;
  isActive: boolean;
}

export interface PlaceLegalHoldRequest {
  employeeId: string;
  reason: string;
  caseReference: string | null;
}
