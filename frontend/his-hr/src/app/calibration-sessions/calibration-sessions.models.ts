/** `name` must match the GreenLand.Domain.Entities.Hr.CalibrationSessionStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `calibrationSessions.statuses.*` in the i18n catalogs. */
export const CALIBRATION_SESSION_STATUSES = [
  { name: 'Open', translationKey: 'open' },
  { name: 'Closed', translationKey: 'closed' },
] as const;

export interface CalibrationSession {
  id: string;
  cycleId: string;
  cycleName: string;
  name: string;
  orgUnitId: string | null;
  facilityId: string | null;
  calibratorId: string;
  calibratorName: string;
  status: string;
  openedAt: string;
  closedAt: string | null;
}

export interface CalibrationAdjustment {
  id: string;
  sessionId: string;
  performanceReviewId: string;
  originalScore: number;
  adjustedScore: number;
  reason: string;
  adjustedById: string;
  adjustedByName: string;
  adjustedAt: string;
}

export interface CreateCalibrationSessionRequest {
  cycleId: string;
  name: string;
  calibratorId: string;
  orgUnitId: string | null;
  facilityId: string | null;
}

export interface RecordCalibrationAdjustmentRequest {
  performanceReviewId: string;
  adjustedScore: number;
  reason: string;
  adjustedById: string;
}
