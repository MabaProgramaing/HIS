export type ImagingModality = 'XRay' | 'CT' | 'MRI' | 'Ultrasound' | 'Mammography' | 'Fluoroscopy' | 'NuclearMedicine' | 'PET' | 'Other';

export type ImagingStudyStatus = 'Ordered' | 'Scheduled' | 'InProgress' | 'Completed' | 'Reported' | 'Cancelled';

export type Laterality = 'NotApplicable' | 'Left' | 'Right' | 'Bilateral';

export interface ImagingStudy {
  id: string;
  patientId: string;
  encounterId: string | null;
  clinicalOrderId: string | null;
  modality: ImagingModality;
  bodyPart: string;
  laterality: Laterality;
  requestedAt: string | null;
  performedAt: string | null;
  orderingProviderId: string;
  indication: string;
  status: ImagingStudyStatus;
  radiologistId: string | null;
  report: string | null;
  impression: string | null;
  findings: string | null;
  relatedDiagnosisId: string | null;
  externalImageReference: string | null;
  isExternal: boolean;
  sourceFacility: string | null;
  studyInstanceUid: string | null;
  seriesInstanceUid: string | null;
  sopInstanceUid: string | null;
  radiologyStudyDefinitionId?: string | null;
}

export interface OrderImagingStudyRequest {
  patientId: string;
  modality: ImagingModality;
  bodyPart: string;
  laterality: Laterality;
  indication: string;
  encounterId: string | null;
  clinicalOrderId: string | null;
  requestedAt: string | null;
  relatedDiagnosisId: string | null;
  externalImageReference: string | null;
  isExternal: boolean;
  sourceFacility: string | null;
  studyInstanceUid: string | null;
  seriesInstanceUid: string | null;
  sopInstanceUid: string | null;
  radiologyStudyDefinitionId?: string | null;
}

export const IMAGING_MODALITY_OPTIONS: ImagingModality[] = [
  'XRay',
  'CT',
  'MRI',
  'Ultrasound',
  'Mammography',
  'Fluoroscopy',
  'NuclearMedicine',
  'PET',
  'Other',
];

export const LATERALITY_OPTIONS: Laterality[] = ['NotApplicable', 'Left', 'Right', 'Bilateral'];
