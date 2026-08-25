export const EXPOSURE_TYPES = [
  { value: 0, label: 'Needlestick Injury' },
  { value: 1, label: 'Blood / Body Fluid Exposure' },
  { value: 2, label: 'Infectious Disease Exposure' },
  { value: 3, label: 'Chemical Exposure' },
  { value: 4, label: 'Radiation Exposure' },
] as const;

export interface ExposureIncident {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  exposureType: string;
  incidentDateTime: string;
  description: string;
  sourceDetails: string | null;
  immediateActionTaken: string;
  reportedBy: string | null;
  status: string;
  assessedAt: string | null;
  assessmentNotes: string | null;
  prophylaxisGiven: boolean;
  prophylaxisDetails: string | null;
  workRestrictionApplied: boolean;
  workRestrictionDetails: string | null;
  workRestrictionStartDate: string | null;
  workRestrictionEndDate: string | null;
  clearedAt: string | null;
  clearedBy: string | null;
  closedAt: string | null;
  closureNotes: string | null;
  createdAt: string;
}

export interface ExposureFollowUpTest {
  id: string;
  exposureIncidentId: string;
  testType: string;
  testDate: string;
  result: string | null;
  notes: string | null;
  recordedAt: string;
  createdAt: string;
}

export interface ReportExposureIncidentRequest {
  employeeId: string;
  exposureType: number;
  incidentDateTime: string;
  description: string;
  sourceDetails: string | null;
  immediateActionTaken: string;
  reportedBy: string | null;
}
