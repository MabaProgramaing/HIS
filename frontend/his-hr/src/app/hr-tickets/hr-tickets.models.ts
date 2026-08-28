/** `value` and `name` must match GreenLand.Domain.Entities.Hr.TicketCategory exactly -- the API returns Category.ToString().
 * `label` is kept for consumers (e.g. ess.page.ts) that have not migrated to i18n yet; `translationKey` maps to `hrTickets.categories.*`. */
export const TICKET_CATEGORIES = [
  { value: 1, name: 'PayrollIssue', label: 'Payroll Issue', translationKey: 'payrollIssue' },
  { value: 2, name: 'AttendanceIssue', label: 'Attendance Issue', translationKey: 'attendanceIssue' },
  { value: 3, name: 'Leave', label: 'Leave', translationKey: 'leave' },
  { value: 4, name: 'Insurance', label: 'Insurance', translationKey: 'insurance' },
  { value: 5, name: 'EmploymentCertificate', label: 'Employment Certificate', translationKey: 'employmentCertificate' },
  { value: 6, name: 'SalaryCertificate', label: 'Salary Certificate', translationKey: 'salaryCertificate' },
  { value: 7, name: 'ContractQuestion', label: 'Contract Question', translationKey: 'contractQuestion' },
  { value: 8, name: 'BankChange', label: 'Bank Change', translationKey: 'bankChange' },
  { value: 9, name: 'PersonalDataUpdate', label: 'Personal Data Update', translationKey: 'personalDataUpdate' },
  { value: 10, name: 'Complaint', label: 'Complaint', translationKey: 'complaint' },
  { value: 11, name: 'Other', label: 'Other', translationKey: 'other' },
] as const;

/** `value` and `name` must match GreenLand.Domain.Entities.Hr.TicketPriority exactly -- the API returns Priority.ToString().
 * `label` is kept for consumers (e.g. ess.page.ts) that have not migrated to i18n yet; `translationKey` maps to `hrTickets.priorities.*`. */
export const TICKET_PRIORITIES = [
  { value: 1, name: 'Low', label: 'Low', translationKey: 'low' },
  { value: 2, name: 'Normal', label: 'Normal', translationKey: 'normal' },
  { value: 3, name: 'High', label: 'High', translationKey: 'high' },
  { value: 4, name: 'Urgent', label: 'Urgent', translationKey: 'urgent' },
] as const;

/** GreenLand.Domain.Entities.Hr.TicketStatus lifecycle: Open -> Assigned -> InProgress -> Resolved -> Closed, with Escalated reachable from any open state.
 * `value` and `name` match the enum exactly -- the API returns Status.ToString(). `translationKey` maps to `hrTickets.statuses.*`. */
export const TICKET_STATUSES = [
  { value: 1, name: 'Open', translationKey: 'open' },
  { value: 2, name: 'Assigned', translationKey: 'assigned' },
  { value: 3, name: 'InProgress', translationKey: 'inProgress' },
  { value: 4, name: 'Escalated', translationKey: 'escalated' },
  { value: 5, name: 'Resolved', translationKey: 'resolved' },
  { value: 6, name: 'Closed', translationKey: 'closed' },
] as const;

/** Looks up the `hrTickets.categories.*` key for a raw Category.ToString() value returned by the API. */
export function ticketCategoryTranslationKey(name: string): string {
  return TICKET_CATEGORIES.find((c) => c.name === name)?.translationKey ?? name;
}

/** Looks up the `hrTickets.priorities.*` key for a raw Priority.ToString() value returned by the API. */
export function ticketPriorityTranslationKey(name: string): string {
  return TICKET_PRIORITIES.find((p) => p.name === name)?.translationKey ?? name;
}

/** Looks up the `hrTickets.statuses.*` key for a raw Status.ToString() value returned by the API. */
export function ticketStatusTranslationKey(name: string): string {
  return TICKET_STATUSES.find((s) => s.name === name)?.translationKey ?? name;
}

export interface HrTicket {
  id: string;
  ticketNumber: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  category: string;
  priority: string;
  subject: string;
  description: string;
  dueBy: string;
  assignedAgentEmployeeId: string | null;
  assignedAgentName: string | null;
  status: string;
  escalationReason: string | null;
  resolutionNotes: string | null;
  resolvedAt: string | null;
  closedAt: string | null;
  createdAt: string;
}

export interface TicketComment {
  id: string;
  ticketId: string;
  authorEmployeeId: string | null;
  authorName: string;
  body: string;
  createdAt: string;
}

export interface CreateHrTicketRequest {
  employeeId: string;
  category: number;
  priority: number;
  subject: string;
  description: string;
}
