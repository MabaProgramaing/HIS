export interface ClinicalTimelineEvent {
  id: string;
  patientId: string;
  encounterId: string | null;
  eventType: string;
  eventTime: string;
  summary: string;
  /** Message key rendered as `emr.timeline.<key>`; null on entries written before keys existed. */
  summaryKey?: string | null;
  /** `{"text":{...},"enum":{...}}` JSON parameters for the key. */
  summaryParams?: string | null;
  sourceEntityType: string;
  sourceEntityId: string;
  providerId: string | null;
  facility: string | null;
  department: string | null;
}
