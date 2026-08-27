import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrCalendarEvent } from './hr-calendar.models';

@Injectable({ providedIn: 'root' })
export class HrCalendarService {
  private readonly apiClient = inject(ApiClient);

  getEvents(from: string, to: string, facilityId: string | null, categories: readonly string[]): Observable<HrCalendarEvent[]> {
    return this.apiClient.get<HrCalendarEvent[]>('/hr/calendar/events', {
      from,
      to,
      facilityId: facilityId ?? undefined,
      categories: categories.length > 0 ? categories : undefined,
    });
  }
}
