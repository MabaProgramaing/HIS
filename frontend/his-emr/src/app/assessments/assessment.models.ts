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
  assessmentTypeItemId?: string | null;
  /** The assessment this one corrects. */
  correctsAssessmentId?: string | null;
  /** Set when the assessment was withdrawn as entered in error; it no longer counts. */
  enteredInErrorAt?: string | null;
  enteredInErrorReason?: string | null;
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

/** A correction: the original is withdrawn with a coded reason and this result replaces it. */
export interface CorrectAssessmentRequest {
  reasonItemId: string;
  score: number | null;
  interpretation: string | null;
  findings: string;
  notes: string | null;
}

/** Common instrument names offered as suggestions -- AssessmentType stays free text since the real-world vocabulary isn't fixed (see PHASE_6 blueprint). */
export const COMMON_ASSESSMENT_TYPES = ['Fall Risk', 'Pain Assessment', 'Nutritional Screening', 'Pressure Injury Risk', 'Cognitive Screening'];
