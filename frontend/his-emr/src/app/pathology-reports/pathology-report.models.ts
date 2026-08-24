export type PathologyReportStatus = 'Preliminary' | 'Final' | 'Amended';

export interface PathologyReportAmendment {
  id: string;
  amendedText: string;
  reason: string;
  amendedBy: string;
  amendedAt: string;
}

export interface PathologyReport {
  id: string;
  patientId: string;
  clinicalOrderId: string | null;
  specimenDescription: string;
  collectedAt: string | null;
  grossDescription: string | null;
  microscopicDescription: string | null;
  diagnosis: string | null;
  finalInterpretation: string | null;
  pathologistId: string | null;
  status: PathologyReportStatus;
  reportedAt: string | null;
  amendments: PathologyReportAmendment[];
}

export interface PathologyReportSummary {
  id: string;
  patientId: string;
  specimenDescription: string;
  diagnosis: string | null;
  status: PathologyReportStatus;
  reportedAt: string | null;
  createdAt: string;
}

export interface RecordPathologyReportRequest {
  patientId: string;
  specimenDescription: string;
  clinicalOrderId: string | null;
  collectedAt: string | null;
  grossDescription: string | null;
  microscopicDescription: string | null;
}
