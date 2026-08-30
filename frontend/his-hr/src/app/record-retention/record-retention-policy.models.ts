export const RECORD_RETENTION_CATEGORIES = [
  { value: 1, name: 'EmployeeFile' },
  { value: 2, name: 'PayrollRecords' },
  { value: 3, name: 'DisciplinaryRecords' },
  { value: 4, name: 'CredentialingRecords' },
  { value: 5, name: 'AttendanceRecords' },
  { value: 6, name: 'RecruitmentRecords' },
] as const;

export interface RecordRetentionPolicy {
  id: string;
  category: string;
  facilityId: string | null;
  facilityName: string | null;
  retentionYears: number;
  effectiveFrom: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateRecordRetentionPolicyRequest {
  category: number;
  facilityId: string | null;
  effectiveFrom: string;
  retentionYears: number;
}

export interface ReviseRecordRetentionPolicyRequest {
  previousPolicyId: string;
  effectiveFrom: string;
  retentionYears: number;
}

export interface RetentionComplianceRecord {
  employeeId: string;
  employeeName: string;
  lastWorkingDate: string;
  retentionYears: number;
  retentionExpiresOn: string;
}
