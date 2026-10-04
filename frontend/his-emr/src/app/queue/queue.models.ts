export type QueueStatus = 'Waiting' | 'Called' | 'InConsultation' | 'Completed' | 'Skipped' | 'Left';
export type QueuePriority = 'Normal' | 'Priority' | 'Urgent';
export type QueueSource = 'Appointment' | 'WalkIn';
export type QueueAction = 'Call' | 'Start' | 'Complete' | 'Skip' | 'Requeue' | 'Leave' | 'SetPriority';

export const QUEUE_PRIORITIES: QueuePriority[] = ['Normal', 'Priority', 'Urgent'];

export interface QueueEntry {
  id: string;
  ticketNumber: number;
  status: QueueStatus;
  priority: QueuePriority;
  source: QueueSource;
  patientId: string;
  patientName: string;
  patientMrn: string;
  providerId: string;
  providerName: string;
  departmentItemId: string;
  department: string;
  appointmentId: string | null;
  appointmentStartAt: string | null;
  arrivedAt: string;
  calledAt: string | null;
  callCount: number;
  roomItemId: string | null;
  room: string | null;
  startedAt: string | null;
  completedAt: string | null;
  encounterId: string | null;
  position: number | null;
  waitingMinutes: number;
}

export interface QueueDoctor {
  providerId: string;
  providerName: string;
  waiting: number;
  seen: number;
  nowServingTicket: number | null;
  nowServingRoom: string | null;
  averageWaitMinutes: number | null;
  longestWaitMinutes: number | null;
}

export interface ClinicQueue {
  clinicDate: string;
  entries: QueueEntry[];
  doctors: QueueDoctor[];
}

export interface QueueCalled {
  id: string;
  ticketNumber: number;
  patientId: string;
  patientName: string;
  room: string | null;
}

export interface QueueDisplayCall {
  id: string;
  ticketNumber: number;
  providerName: string;
  department: string;
  departmentAr: string | null;
  room: string | null;
  roomAr: string | null;
  status: QueueStatus;
  calledAt: string;
  callCount: number;
}

export interface QueueDisplayDoctor {
  providerId: string;
  providerName: string;
  department: string;
  departmentAr: string | null;
  nextTickets: number[];
  waiting: number;
}

export interface QueueDisplay {
  serverTime: string;
  calls: QueueDisplayCall[];
  doctors: QueueDisplayDoctor[];
}

export function queueStatusKey(status: QueueStatus): string {
  return `emr.s.queueStatus${status}`;
}

export function queuePriorityKey(priority: QueuePriority): string {
  return `emr.s.queuePriority${priority}`;
}
