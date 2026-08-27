/** `value` must match GreenLand.Domain.Entities.Hr.TicketCategory. */
export const TICKET_CATEGORIES = [
  { value: 1, label: 'Payroll Issue' },
  { value: 2, label: 'Attendance Issue' },
  { value: 3, label: 'Leave' },
  { value: 4, label: 'Insurance' },
  { value: 5, label: 'Employment Certificate' },
  { value: 6, label: 'Salary Certificate' },
  { value: 7, label: 'Contract Question' },
  { value: 8, label: 'Bank Change' },
  { value: 9, label: 'Personal Data Update' },
  { value: 10, label: 'Complaint' },
  { value: 11, label: 'Other' },
] as const;

/** `value` must match GreenLand.Domain.Entities.Hr.TicketPriority. */
export const TICKET_PRIORITIES = [
  { value: 1, label: 'Low' },
  { value: 2, label: 'Normal' },
  { value: 3, label: 'High' },
  { value: 4, label: 'Urgent' },
] as const;

/** GreenLand.Domain.Entities.Hr.TicketStatus lifecycle: Open -> Assigned -> InProgress -> Resolved -> Closed, with Escalated reachable from any open state. */
export const TICKET_STATUSES = ['Open', 'Assigned', 'InProgress', 'Escalated', 'Resolved', 'Closed'];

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
