export interface StaffingCoverageRow {
  orgUnitId: string;
  orgUnitName: string;
  facilityId: string;
  jobId: string;
  jobName: string;
  metricType: string;
  requiredHeadcount: number;
  currentHeadcount: number;
  gap: number;
}

export interface ActiveOnCallAssignment {
  id: string;
  employeeId: string;
  employeeName: string;
  orgUnitId: string;
  orgUnitName: string;
  type: string;
  priority: number;
  backupEmployeeId: string | null;
  backupEmployeeName: string | null;
  scheduledStart: string;
  scheduledEnd: string;
}

export interface UnresolvedPunch {
  employeeId: string;
  employeeName: string;
  orgUnitId: string;
  orgUnitName: string;
  hasMissingPunch: boolean;
  isAbsent: boolean;
}

export interface WorkforceOperationsDashboard {
  asOfDate: string;
  coverage: StaffingCoverageRow[];
  activeOnCall: ActiveOnCallAssignment[];
  unresolvedPunchesToday: UnresolvedPunch[];
}
