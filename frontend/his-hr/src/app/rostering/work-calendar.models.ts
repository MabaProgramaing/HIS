export interface WorkCalendar {
  id: string;
  facilityId: string | null;
  facilityName: string | null;
  weekendDay1: string;
  weekendDay2: string | null;
  effectiveFrom: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateWorkCalendarRequest {
  facilityId: string | null;
  effectiveFrom: string;
  weekendDay1: number;
  weekendDay2: number | null;
}

export interface ReviseWorkCalendarRequest {
  previousCalendarId: string;
  effectiveFrom: string;
  weekendDay1: number;
  weekendDay2: number | null;
}
