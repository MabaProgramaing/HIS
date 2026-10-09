export type NursingTaskStatus = 'Open' | 'Claimed' | 'Completed' | 'Cancelled';
export type NursingTaskPriority = 'Low' | 'Normal' | 'High' | 'Critical';

export const NURSING_TASK_PRIORITIES: NursingTaskPriority[] = ['Low', 'Normal', 'High', 'Critical'];

/** Repeat intervals offered when creating a task, in minutes (null = once). */
export const REPEAT_OPTIONS: (number | null)[] = [null, 60, 120, 240, 360, 480, 720, 1440];

export interface NursingTask {
  id: string;
  patientId: string;
  patientName: string | null;
  patientMrn: string | null;
  bed: string | null;
  taskTypeItemId: string | null;
  title: string;
  titleAr: string | null;
  instructions: string | null;
  priority: NursingTaskPriority;
  dueAt: string;
  graceMinutes: number;
  status: NursingTaskStatus;
  assigneeId: string | null;
  assigneeName: string | null;
  overdue: boolean;
  /** 0 = on time, 1 = overdue (nurse told), 2 = escalated (charge nurse told). */
  escalationLevel: number;
  repeatEveryMinutes: number | null;
  repeatUntil: string | null;
  seriesId: string;
  completedAt: string | null;
  completedByName: string | null;
  completionNote: string | null;
  cancelledAt: string | null;
  cancellationReason: string | null;
}

export interface WardNursingWorklist {
  wardId: string;
  ward: string;
  wardAr: string | null;
  chargeNurseId: string | null;
  chargeNurse: string | null;
  chargeNurseSince: string | null;
  tasks: NursingTask[];
  recentlyDone: NursingTask[];
}

export interface NursingTaskType {
  taskTypeItemId: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  graceMinutes: number;
  isDefault: boolean;
}

export interface CreateNursingTaskRequest {
  patientId: string;
  taskTypeItemId: string;
  dueAt: string;
  priority: NursingTaskPriority;
  instructions: string | null;
  repeatEveryMinutes: number | null;
  repeatUntil: string | null;
  assignToMe: boolean;
}

export function isOpen(task: NursingTask): boolean {
  return task.status === 'Open' || task.status === 'Claimed';
}

/** "every 2 h" style label key + params for a repeat interval. */
export function repeatLabel(minutes: number | null): { key: string; params?: Record<string, number> } {
  if (!minutes) {
    return { key: 'emr.nt.once' };
  }
  return minutes % 60 === 0 ? { key: 'emr.nt.everyHours', params: { n: minutes / 60 } } : { key: 'emr.nt.everyMinutes', params: { n: minutes } };
}

/** A local datetime-local input value ("yyyy-MM-ddTHH:mm") for an instant. */
export function toLocalInput(date: Date): string {
  const pad = (n: number) => `${n}`.padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

/** Local date + time for display ("yyyy-MM-dd HH:mm"). */
export function localWhen(instant: string): string {
  return toLocalInput(new Date(instant)).replace('T', ' ');
}
