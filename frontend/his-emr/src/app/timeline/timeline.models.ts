export interface ClinicalTimelineEvent {
  id: string;
  patientId: string;
  encounterId: string | null;
  eventType: string;
  eventTime: string;
  summary: string;
  sourceEntityType: string;
  sourceEntityId: string;
  providerId: string | null;
  facility: string | null;
  department: string | null;
}
