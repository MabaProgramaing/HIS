export interface Assessment {
  id: string;
  patientId: string;
  encounterId: string | null;
  assessmentType: string;
  score: number | null;
  interpretation: string | null;
  findings: string;
  notes: string | null;
  assessedBy: string;
  assessedAt: string;
}

export interface RecordAssessmentRequest {
  patientId: string;
  assessmentType: string | null;
  assessmentTypeItemId?: string | null;
  findings: string;
  encounterId: string | null;
  score: number | null;
  interpretation: string | null;
  notes: string | null;
}

export interface UpdateAssessmentRequest {
  id: string;
  score: number | null;
  interpretation: string | null;
  findings: string;
  notes: string | null;
}

/** Common instrument names offered as suggestions -- AssessmentType stays free text since the real-world vocabulary isn't fixed (see PHASE_6 blueprint). */
export const COMMON_ASSESSMENT_TYPES = ['Fall Risk', 'Pain Assessment', 'Nutritional Screening', 'Pressure Injury Risk', 'Cognitive Screening'];
