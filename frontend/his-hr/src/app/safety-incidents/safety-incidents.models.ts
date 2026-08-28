/** `name` must match the GreenLand.Domain.Entities.Hr.SafetyIncidentType enum member exactly -- the API returns the type as ToString().
 * `translationKey` maps to `safetyIncidents.types.*` in the i18n catalogs. */
export const SAFETY_INCIDENT_TYPES = [
  { value: 0, name: 'EmployeeInjury', translationKey: 'employeeInjury' },
  { value: 1, name: 'WorkplaceAccident', translationKey: 'workplaceAccident' },
  { value: 2, name: 'LostTimeInjury', translationKey: 'lostTimeInjury' },
  { value: 3, name: 'WorkplaceViolence', translationKey: 'workplaceViolence' },
  { value: 4, name: 'ExposureIncident', translationKey: 'exposureIncident' },
  { value: 5, name: 'NearMiss', translationKey: 'nearMiss' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.SafetyIncidentSeverity enum member exactly -- the API returns the severity as ToString().
 * `translationKey` maps to `safetyIncidents.severities.*` in the i18n catalogs. */
export const SAFETY_INCIDENT_SEVERITIES = [
  { value: 0, name: 'Minor', translationKey: 'minor' },
  { value: 1, name: 'Moderate', translationKey: 'moderate' },
  { value: 2, name: 'Serious', translationKey: 'serious' },
  { value: 3, name: 'Critical', translationKey: 'critical' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.SafetyIncidentStatus enum member exactly -- the API returns the status as ToString().
 * `translationKey` maps to `safetyIncidents.statuses.*` in the i18n catalogs. */
export const SAFETY_INCIDENT_STATUSES = [
  { name: 'Reported', translationKey: 'reported' },
  { name: 'UnderInvestigation', translationKey: 'underInvestigation' },
  { name: 'ActionTaken', translationKey: 'actionTaken' },
  { name: 'Closed', translationKey: 'closed' },
] as const;

export interface SafetyIncident {
  id: string;
  facilityId: string;
  facilityName: string;
  orgUnitId: string | null;
  orgUnitName: string | null;
  reportedByEmployeeId: string;
  reportedByEmployeeName: string;
  injuredEmployeeId: string | null;
  injuredEmployeeName: string | null;
  incidentType: string;
  severity: string;
  incidentDateTime: string;
  location: string | null;
  description: string;
  linkedExposureIncidentId: string | null;
  status: string;
  investigatorId: string | null;
  investigatorName: string | null;
  rootCause: string | null;
  correctiveActions: string | null;
  preventiveActions: string | null;
  actionsTakenAt: string | null;
  returnToWorkDate: string | null;
  closedAt: string | null;
  closureNotes: string | null;
  createdAt: string;
}

export interface ReportSafetyIncidentRequest {
  facilityId: string;
  orgUnitId: string | null;
  reportedByEmployeeId: string;
  injuredEmployeeId: string | null;
  incidentType: number;
  severity: number;
  incidentDateTime: string;
  location: string | null;
  description: string;
  linkedExposureIncidentId: string | null;
}
