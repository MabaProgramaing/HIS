export interface EmployeeAccessStatus {
  employeeId: string;
  userId: string | null;
  username: string | null;
  isUserActive: boolean | null;
}
