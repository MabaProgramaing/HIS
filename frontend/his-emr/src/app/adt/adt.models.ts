export type AdmissionType = 'Emergency' | 'Elective' | 'Transfer' | 'Maternity' | 'Newborn' | 'Other';
export type AdmissionSource = 'EmergencyDepartment' | 'OutpatientClinic' | 'Referral' | 'ExternalTransfer' | 'Direct';
export type AdmissionStatus = 'Active' | 'Discharged' | 'Cancelled';

export interface Ward {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  isActive: boolean;
  careLevel: 'General' | 'HighDependency' | 'IntensiveCare';
}

export interface Room {
  id: string;
  wardId: string;
  code: string;
  nameEn: string | null;
  isActive: boolean;
}

export interface BedInfo {
  id: string;
  roomId: string;
  code: string;
  status: string;
  isActive: boolean;
}

export interface AvailableBed {
  bedId: string;
  bedCode: string;
  roomId: string;
  roomCode: string;
  wardId: string;
  wardCode: string;
  wardNameEn: string;
  wardNameAr: string | null;
}

export interface Admission {
  id: string;
  patientId: string;
  encounterId: string | null;
  admissionType: AdmissionType;
  source: AdmissionSource;
  admittingProviderId: string;
  responsibleProviderId: string;
  admittingDiagnosisId: string | null;
  admittingDiagnosisText: string | null;
  wardId: string;
  roomId: string;
  bedId: string;
  wardNameEn: string;
  roomCode: string;
  bedCode: string;
  admittedAt: string;
  status: AdmissionStatus;
  plannedDischargeAt: string | null;
  dischargedAt: string | null;
  dischargeDisposition: string | null;
  cancellationReason: string | null;
}

export interface AdmissionTransfer {
  id: string;
  admissionId: string;
  transferType: string;
  fromWardId: string | null;
  fromRoomId: string | null;
  fromBedId: string | null;
  toWardId: string | null;
  toRoomId: string | null;
  toBedId: string | null;
  fromProviderId: string | null;
  toProviderId: string | null;
  reasonItemId: string | null;
  reason: string | null;
  transferredBy: string;
  transferredAt: string;
}

export const ADMISSION_TYPE_OPTIONS: AdmissionType[] = ['Emergency', 'Elective', 'Transfer', 'Maternity', 'Newborn', 'Other'];
export const ADMISSION_SOURCE_OPTIONS: AdmissionSource[] = ['EmergencyDepartment', 'OutpatientClinic', 'Referral', 'ExternalTransfer', 'Direct'];
export const DISCHARGE_DISPOSITION_OPTIONS = [
  'Home', 'HomeWithHomeHealth', 'TransferredToAnotherFacility', 'SkilledNursingFacility',
  'AgainstMedicalAdvice', 'Expired', 'Other',
];

/** One occupied bed on the ward board (spec §45). */
export interface InpatientCensusItem {
  admissionId: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  dateOfBirth: string;
  biologicalSex: string;
  wardId: string;
  wardName: string;
  roomCode: string;
  bedCode: string;
  admissionType: string;
  admittingDiagnosis: string | null;
  admittedAt: string;
  plannedDischargeAt: string | null;
  responsibleProviderId: string;
  responsibleProviderName: string | null;
  activeAlertCount: number;
  criticalAlertCount: number;
  unacknowledgedCriticalResultCount: number;
  activeAllergyCount: number;
  isVip: boolean;
}
