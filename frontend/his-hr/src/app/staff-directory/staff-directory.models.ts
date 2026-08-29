export interface StaffDirectoryEntry {
  employeeId: string;
  employeeNumber: string;
  fullName: string;
  jobTitle: string | null;
  orgUnitId: string;
  orgUnitName: string;
  facilityName: string;
  workEmail: string | null;
}

export interface DirectReport {
  employeeId: string;
  employeeNumber: string;
  fullName: string;
  jobTitle: string | null;
  isActingOrTemporary: boolean;
  effectiveFrom: string;
  effectiveTo: string | null;
}
