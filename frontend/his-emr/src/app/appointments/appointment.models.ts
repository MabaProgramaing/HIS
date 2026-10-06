export type AppointmentStatus = 'Booked' | 'CheckedIn' | 'Completed' | 'Cancelled' | 'NoShow';

export const APPOINTMENT_STATUSES: AppointmentStatus[] = ['Booked', 'CheckedIn', 'Completed', 'Cancelled', 'NoShow'];

export type ClinicDay = 'Saturday' | 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday';

/** The Palestinian working week starts on Saturday, so that is the order the week is shown in. */
export const CLINIC_DAYS: ClinicDay[] = ['Saturday', 'Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'];

export const SLOT_LENGTHS = [10, 15, 20, 30, 45, 60];

export interface Appointment {
  id: string;
  patientId: string;
  patientName: string;
  patientMrn: string;
  patientPhone: string | null;
  providerId: string;
  providerName: string;
  departmentItemId: string;
  department: string;
  startAt: string;
  endAt: string;
  clinicDate: string;
  reasonItemId: string | null;
  reason: string | null;
  notes: string | null;
  status: AppointmentStatus;
  queueNumber: number | null;
  checkedInAt: string | null;
  encounterId: string | null;
  cancellationReason: string | null;
  lastReminder: AppointmentReminderSummary | null;
  /** Where the appointment's charges stand; null when nothing has been charged. */
  billingStatus: 'Unbilled' | 'Due' | 'Paid' | null;
}

export type ReminderChannel = 'Sms' | 'Email' | 'WhatsApp';
export type ReminderStatus = 'Sent' | 'Failed' | 'NotConfigured' | 'NoAddress';
export type ReminderKind = 'Confirmation' | 'DayBefore' | 'SameDay' | 'Manual';

export interface AppointmentReminderSummary {
  kind: ReminderKind;
  channel: ReminderChannel;
  status: ReminderStatus;
  attemptedAt: string;
  detail: string | null;
}

export interface AppointmentReminder extends AppointmentReminderSummary {
  id: string;
  recipient: string | null;
  message: string;
}

export interface WhatsAppReminder {
  phone: string;
  message: string;
  url: string;
}

export interface ReminderSettings {
  isEnabled: boolean;
  smsEnabled: boolean;
  emailEnabled: boolean;
  sendConfirmation: boolean;
  sendDayBefore: boolean;
  dayBeforeHours: number;
  sendSameDay: boolean;
  sameDayHours: number;
  quietFrom: string;
  quietUntil: string;
  hospitalNameAr: string;
  hospitalNameEn: string;
  confirmationTemplateAr: string;
  confirmationTemplateEn: string;
  reminderTemplateAr: string;
  reminderTemplateEn: string;
}

export interface ReminderSettingsView extends ReminderSettings {
  smsConfigured: boolean;
  emailConfigured: boolean;
  placeholders: string[];
}

export interface AppointmentSlot {
  startAt: string;
  endAt: string;
  clinicScheduleId: string;
  departmentItemId: string;
  department: string;
  isAvailable: boolean;
  isPast: boolean;
}

export interface ClinicSchedule {
  id: string;
  providerId: string;
  providerName: string;
  departmentItemId: string;
  department: string;
  dayOfWeek: ClinicDay;
  startTime: string;
  endTime: string;
  slotMinutes: number;
  timeZoneId: string;
  effectiveFrom: string | null;
  effectiveTo: string | null;
  isActive: boolean;
}

export interface ClinicScheduleRequest {
  departmentItemId: string;
  dayOfWeek: ClinicDay;
  startTime: string;
  endTime: string;
  slotMinutes: number;
  timeZoneId?: string | null;
  effectiveFrom?: string | null;
  effectiveTo?: string | null;
}

/** "YYYY-MM-DD" for a local calendar day -- never via toISOString, which would shift it to UTC. */
export function localDateKey(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/** "HH:mm" in the viewer's local time (the clinic's, for staff working in it). */
export function localTime(instant: string): string {
  const date = new Date(instant);
  return `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`;
}

export function addDays(dateKey: string, days: number): string {
  const [year, month, day] = dateKey.split('-').map(Number);
  return localDateKey(new Date(year, month - 1, day + days));
}

export function statusKey(status: AppointmentStatus): string {
  return `emr.s.appointmentStatus${status}`;
}

export function dayKey(day: ClinicDay): string {
  return `emr.s.day${day}`;
}
