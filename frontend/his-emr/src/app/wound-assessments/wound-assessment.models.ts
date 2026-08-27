import { Laterality } from '../imaging-studies/imaging-study.models';

export interface WoundAssessment {
  id: string;
  patientId: string;
  encounterId: string | null;
  anatomicalStructureId: string | null;
  laterality: Laterality;
  location: string;
  woundType: string;
  lengthCm: number | null;
  widthCm: number | null;
  depthCm: number | null;
  stage: string | null;
  appearance: string | null;
  exudate: string | null;
  odor: string | null;
  surroundingSkin: string | null;
  pain: number | null;
  treatment: string | null;
  dressing: string | null;
  followUpDate: string | null;
  assessedBy: string;
  assessedAt: string;
}

export interface RecordWoundAssessmentRequest {
  patientId: string;
  location: string;
  woundType: string | null;
  encounterId: string | null;
  anatomicalStructureId: string | null;
  laterality: Laterality;
  lengthCm: number | null;
  widthCm: number | null;
  depthCm: number | null;
  stage: string | null;
  appearance: string | null;
  exudate: string | null;
  odor: string | null;
  surroundingSkin: string | null;
  pain: number | null;
  treatment: string | null;
  dressing: string | null;
  followUpDate: string | null;
  woundTypeItemId?: string | null;
  stageItemId?: string | null;
}
