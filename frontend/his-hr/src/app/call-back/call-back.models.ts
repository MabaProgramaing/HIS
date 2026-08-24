export const CALL_BACK_STATUSES = ['Pending', 'Approved', 'Rejected'];

export interface CallBackEvent {
  id: string;
  employeeId: string;
  employeeName: string;
  callTime: string;
  calledByEmployeeId: string;
  calledByEmployeeName: string;
  reason: string;
  arrivalAt: string | null;
  departureAt: string | null;
  workedHours: number | null;
  compensation: number | null;
  status: string;
}
