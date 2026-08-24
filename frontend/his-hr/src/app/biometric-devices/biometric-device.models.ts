/** `name` must match the GreenLand.Domain.Entities.Hr.BiometricDeviceType enum member exactly -- the API returns Type.ToString(). */
export const DEVICE_TYPES = [
  { value: 1, name: 'Fingerprint', label: 'Fingerprint' },
  { value: 2, name: 'FaceRecognition', label: 'Face Recognition' },
  { value: 3, name: 'Rfid', label: 'RFID' },
  { value: 4, name: 'Nfc', label: 'NFC' },
  { value: 5, name: 'AccessControlTerminal', label: 'Access Control Terminal' },
] as const;

export interface BiometricDevice {
  id: string;
  facilityId: string;
  facilityName: string;
  orgUnitId: string | null;
  orgUnitName: string | null;
  deviceSerial: string;
  name: string;
  type: string;
  vendorName: string;
  ipAddress: string | null;
  location: string | null;
  isActive: boolean;
  lastSyncAt: string | null;
}

export interface CreateBiometricDeviceRequest {
  facilityId: string;
  orgUnitId: string | null;
  deviceSerial: string;
  name: string;
  type: number;
  vendorName: string;
  ipAddress: string | null;
  location: string | null;
}

export interface UpdateBiometricDeviceRequest {
  id: string;
  name: string;
  type: number;
  vendorName: string;
  ipAddress: string | null;
  location: string | null;
  orgUnitId: string | null;
}
