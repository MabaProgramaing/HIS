/**
 * Timeline event types are written by the backend as dotted machine names
 * (`emr.medication.prescribed`). Clinicians filter by clinical area, not by event name, so the
 * timeline groups them by prefix and knows which chart tab owns each area (spec §11, §91).
 */
export interface TimelineCategory {
  label: string;
  prefix: string;
  /** Chart tab that owns records of this kind, for the "open" action on an expanded event. */
  tab: string;
}

export const TIMELINE_CATEGORIES: TimelineCategory[] = [
  { label: 'Encounters', prefix: 'emr.encounter.', tab: 'encounters' },
  { label: 'Admissions', prefix: 'emr.admission.', tab: 'admissions' },
  { label: 'Triage', prefix: 'emr.triage.', tab: 'triage' },
  { label: 'Problems', prefix: 'emr.problem.', tab: 'problems' },
  { label: 'Diagnoses', prefix: 'emr.diagnosis.', tab: 'diagnoses' },
  { label: 'Allergies', prefix: 'emr.allergy.', tab: 'allergies' },
  { label: 'Clinical notes', prefix: 'emr.clinical_note.', tab: 'clinicalNotes' },
  { label: 'Vital signs', prefix: 'emr.vital_signs.', tab: 'vitals' },
  { label: 'Assessments', prefix: 'emr.assessment.', tab: 'assessments' },
  { label: 'Orders', prefix: 'emr.order.', tab: 'orders' },
  { label: 'Laboratory', prefix: 'emr.laboratory_result.', tab: 'labResults' },
  { label: 'Radiology', prefix: 'emr.imaging_study.', tab: 'imaging' },
  { label: 'Pathology', prefix: 'emr.pathology_report.', tab: 'pathology' },
  { label: 'Medications', prefix: 'emr.medication.', tab: 'medications' },
  { label: 'Procedures', prefix: 'emr.procedure.', tab: 'procedures' },
  { label: 'Immunizations', prefix: 'emr.immunization.', tab: 'immunizations' },
  { label: 'Care plans', prefix: 'emr.care_plan.', tab: 'carePlans' },
  { label: 'Intake / output', prefix: 'emr.intake_output.', tab: 'intakeOutput' },
  { label: 'Wounds', prefix: 'emr.wound_assessment.', tab: 'woundAssessments' },
  { label: 'Anatomical findings', prefix: 'emr.anatomical_finding.', tab: 'anatomicalMap' },
  { label: 'Referrals', prefix: 'emr.referral.', tab: 'referrals' },
  { label: 'Consultations', prefix: 'emr.consultation.', tab: 'consultations' },
  { label: 'Documents', prefix: 'emr.document.', tab: 'documents' },
  { label: 'Pregnancy', prefix: 'emr.pregnancy_record.', tab: 'pregnancy' },
  { label: 'Clinical alerts', prefix: 'emr.clinical_alert.', tab: 'alerts' },
  { label: 'Discharge', prefix: 'emr.discharge_summary.', tab: 'discharge' },
  { label: 'Medical history', prefix: 'emr.past_medical_history.', tab: 'history' },
  { label: 'Family history', prefix: 'emr.family_history.', tab: 'history' },
  { label: 'Social history', prefix: 'emr.social_history.', tab: 'history' },
  { label: 'Patient record', prefix: 'emr.patient.', tab: 'overview' },
];

export function timelineCategoryFor(eventType: string): TimelineCategory | null {
  return TIMELINE_CATEGORIES.find((category) => eventType.startsWith(category.prefix)) ?? null;
}
