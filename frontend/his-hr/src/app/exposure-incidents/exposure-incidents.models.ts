/** `name` must match the GreenLand.Domain.Entities.Hr.ExposureType enum member exactly -- the API returns the type as ToString().
 * `translationKey` maps to `exposureIncidents.types.*` in the i18n catalogs. */
export const EXPOSURE_TYPES = [
  { value: 0, name: 'NeedlestickInjury', translationKey: 'needlestickInjury' },
  { value: 1, name: 'BloodBodyFluidExposure', translationKey: 'bloodBodyFluidExposure' },
  { value: 2, name: 'InfectiousDiseaseExposure', translationKey: 'infectiousDiseaseExposure' },
  { value: 3, name: 'ChemicalExposure', translationKey: 'chemicalExposure' },
  { value: 4, name: 'RadiationExposure', translationKey: 'radiationExposure' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ExposureIncidentStatus enum member exactly -- the API returns the status as ToString().
 * `translationKey` maps to `exposureIncidents.statuses.*` in the i18n catalogs. */
export const EXPOSURE_INCIDENT_STATUSES = [
  { name: 'Reported', translationKey: 'reported' },
  { name: 'UnderManagement', translationKey: 'underManagement' },
  { name: 'Closed', translationKey: 'closed' },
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
