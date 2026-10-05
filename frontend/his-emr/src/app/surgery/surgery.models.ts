export type SurgeryCaseStatus = 'Booked' | 'InTheatre' | 'InRecovery' | 'Completed' | 'Cancelled';
export type Laterality = 'NotApplicable' | 'Left' | 'Right' | 'Bilateral';
export type ProcedureOutcome = 'Successful' | 'PartiallySuccessful' | 'Aborted' | 'Complicated';

export type AnaesthesiaType = 'General' | 'Regional' | 'Spinal' | 'Epidural' | 'Local' | 'Sedation' | 'Combined';
export type AnaesthesiaRecordStatus = 'Assessment' | 'InProgress' | 'Completed';
export type AnaesthesiaEventType =
  | 'Induction'
  | 'AirwaySecured'
  | 'MedicationGiven'
  | 'FluidGiven'
  | 'Observation'
  | 'Incident'
  | 'Emergence'
  | 'HandoverToRecovery';

export interface SurgeryCase {
  id: string;
  patientId: string;
  encounterId: string | null;
  admissionId: string | null;
  plannedProcedureDefinitionId: string | null;
  plannedProcedureName: string;
  preOperativeDiagnosisId: string | null;
  preOperativeDiagnosisText: string | null;
  primarySurgeonId: string;
  primarySurgeonName: string | null;
  assistants: string | null;
  laterality: Laterality;
  anatomicalSiteItemId: string | null;
  anatomicalSite: string | null;
  scheduledFor: string;
  theatreLocation: string | null;
  status: SurgeryCaseStatus;
  consentId: string | null;
  safetyChecklistCompleted: boolean;
  preOperativeAssessment: string | null;
  asaClassificationItemId: string | null;
  asaClassification: string | null;
  preOperativeRisks: string | null;
  startedAt: string | null;
  endedAt: string | null;
  performedProcedureDefinitionId: string | null;
  performedProcedureName: string | null;
  operativeFindings: string | null;
  implantsUsed: string | null;
  materialsUsed: string | null;
  estimatedBloodLoss: string | null;
  /** Coded estimated blood loss; `estimatedBloodLoss` is its readable snapshot (and the text of older records). */
  estimatedBloodLossMl: number | null;
  intraOperativeComplications: string | null;
  postOperativeDiagnosisId: string | null;
  postOperativeDiagnosisText: string | null;
  recoveryNotes: string | null;
  postOperativeInstructions: string | null;
  outcome: ProcedureOutcome | null;
  operativeReport: string | null;
  reportSignedAt: string | null;
  cancellationReason: string | null;
}

export interface AnaesthesiaEvent {
  id: string;
  eventType: AnaesthesiaEventType;
  occurredAt: string;
  description: string;
  medicationDefinitionId: string | null;
  dose: string | null;
  route: string | null;
  doseValue?: number | null;
  doseUnitItemId?: string | null;
  routeItemId?: string | null;
  heartRate: number | null;
  systolicBloodPressure: number | null;
  diastolicBloodPressure: number | null;
  oxygenSaturation: number | null;
}

export interface AnaesthesiaRecord {
  id: string;
  surgeryCaseId: string;
  patientId: string;
  anaesthetistId: string;
  anaesthetistName: string | null;
  anaesthesiaType: AnaesthesiaType;
  status: AnaesthesiaRecordStatus;
  asaClassificationItemId: string | null;
  asaClassification: string | null;
  airwayAssessmentItemId: string | null;
  airwayAssessment: string | null;
  relevantHistory: string | null;
  fastingStatus: string | null;
  anaesthesiaPlan: string | null;
  identifiedRisks: string | null;
  startedAt: string | null;
  endedAt: string | null;
  monitoringUsed: string | null;
  recoveryNotes: string | null;
  aldreteScore: number | null;
  postAnaestheticInstructions: string | null;
  events: AnaesthesiaEvent[];
}

/** One row on the theatre list: what is booked, for whom, and how far it has got. */
export interface TheatreListItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  plannedProcedureName: string;
  laterality: Laterality;
  anatomicalSite: string | null;
  scheduledFor: string;
  theatreLocation: string | null;
  status: SurgeryCaseStatus;
  primarySurgeonId: string;
  primarySurgeonName: string | null;
  consentRecorded: boolean;
  safetyChecklistCompleted: boolean;
}

export interface BookSurgeryCaseRequest {
  patientId: string;
  scheduledFor: string;
  primarySurgeonId: string;
  laterality: Laterality;
  plannedProcedureDefinitionId: string | null;
  plannedProcedureName: string | null;
  encounterId: string | null;
  admissionId: string | null;
  preOperativeDiagnosisId: string | null;
  preOperativeDiagnosisText: string | null;
  anatomicalSiteItemId: string | null;
  anatomicalSite: string | null;
  assistants: string | null;
  theatreLocation: string | null;
}

export interface RecordPreOperativeRequest {
  consentId: string | null;
  safetyChecklistCompleted: boolean;
  preOperativeAssessment: string | null;
  asaClassificationItemId: string | null;
  asaClassification: string | null;
  preOperativeRisks: string | null;
}

export interface RecordIntraOperativeRequest {
  performedProcedureDefinitionId: string | null;
  performedProcedureName: string | null;
  operativeFindings: string | null;
  implantsUsed: string | null;
  materialsUsed: string | null;
  estimatedBloodLoss: string | null;
  /** Coded estimated blood loss; `estimatedBloodLoss` is its readable snapshot (and the text of older records). */
  estimatedBloodLossMl: number | null;
  intraOperativeComplications: string | null;
}

export interface RecordPostOperativeRequest {
  postOperativeDiagnosisId: string | null;
  postOperativeDiagnosisText: string | null;
  recoveryNotes: string | null;
  postOperativeInstructions: string | null;
  outcome: ProcedureOutcome | null;
  operativeReport: string | null;
}

export interface StartAnaesthesiaAssessmentRequest {
  anaesthesiaType: AnaesthesiaType;
  asaClassificationItemId: string | null;
  asaClassification: string | null;
  airwayAssessmentItemId: string | null;
  airwayAssessment: string | null;
  relevantHistory: string | null;
  fastingStatus: string | null;
  anaesthesiaPlan: string | null;
  identifiedRisks: string | null;
}

export interface LogAnaesthesiaEventRequest {
  eventType: AnaesthesiaEventType;
  occurredAt: string;
  description: string;
  medicationDefinitionId: string | null;
  dose: string | null;
  route: string | null;
  doseValue?: number | null;
  doseUnitItemId?: string | null;
  routeItemId?: string | null;
  heartRate: number | null;
  systolicBloodPressure: number | null;
  diastolicBloodPressure: number | null;
  oxygenSaturation: number | null;
}

export const LATERALITY_OPTIONS: Laterality[] = ['NotApplicable', 'Left', 'Right', 'Bilateral'];
export const PROCEDURE_OUTCOME_OPTIONS: ProcedureOutcome[] = ['Successful', 'PartiallySuccessful', 'Aborted', 'Complicated'];
export const ANAESTHESIA_TYPE_OPTIONS: AnaesthesiaType[] = [
  'General',
  'Regional',
  'Spinal',
  'Epidural',
  'Local',
  'Sedation',
  'Combined',
];
export const ANAESTHESIA_EVENT_TYPE_OPTIONS: AnaesthesiaEventType[] = [
  'Induction',
  'AirwaySecured',
  'MedicationGiven',
  'FluidGiven',
  'Observation',
  'Incident',
  'Emergence',
  'HandoverToRecovery',
];

/** Which stage of the operative record a case is currently accepting (spec §29). */
export function surgeryStage(status: SurgeryCaseStatus): 'pre' | 'intra' | 'post' | 'closed' {
  switch (status) {
    case 'Booked':
      return 'pre';
    case 'InTheatre':
      return 'intra';
    case 'InRecovery':
      return 'post';
    default:
      return 'closed';
  }
}
