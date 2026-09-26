export type ClinicalAlertType =
  | 'AllergyWarning'
  | 'DuplicateOrder'
  | 'DrugInteraction'
  | 'DoseOutOfRange'
  | 'DuplicateTherapeuticClass'
  | 'AllergyCrossReactivity'
  | 'HighAlertMedication';
export type ClinicalAlertSeverity = 'Info' | 'Warning' | 'Critical';
export type ClinicalAlertStatus = 'Active' | 'Acknowledged' | 'Overridden' | 'Expired';

export interface ClinicalAlert {
  id: string;
  patientId: string;
  alertType: ClinicalAlertType;
  severity: ClinicalAlertSeverity;
  message: string;
  recommendation: string | null;
  source: string;
  ruleVersion: number;
  relatedEntityType: string | null;
  relatedEntityId: string | null;
  status: ClinicalAlertStatus;
  expiresAt: string | null;
  acknowledgedBy: string | null;
  acknowledgedAt: string | null;
  overriddenBy: string | null;
  overriddenAt: string | null;
  overrideReason: string | null;
  createdAt: string;
}

export interface ActiveAlertWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  alertType: string;
  severity: string;
  message: string;
  createdAt: string;
}
