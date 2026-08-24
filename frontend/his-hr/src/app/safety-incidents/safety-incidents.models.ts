export const SAFETY_INCIDENT_TYPES = [
  { value: 0, label: 'Employee Injury' },
  { value: 1, label: 'Workplace Accident' },
  { value: 2, label: 'Lost Time Injury' },
  { value: 3, label: 'Workplace Violence' },
  { value: 4, label: 'Exposure Incident' },
  { value: 5, label: 'Near Miss' },
] as const;

export const SAFETY_INCIDENT_SEVERITIES = [
  { value: 0, label: 'Minor' },
  { value: 1, label: 'Moderate' },
  { value: 2, label: 'Serious' },
  { value: 3, label: 'Critical' },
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
