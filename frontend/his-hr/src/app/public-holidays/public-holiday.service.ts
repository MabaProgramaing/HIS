import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePublicHolidayRequest, PublicHoliday, UpdatePublicHolidayRequest } from './public-holiday.models';

@Injectable({ providedIn: 'root' })
export class PublicHolidayService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, dateFrom: string | null, dateTo: string | null, includeInactive: boolean): Observable<PublicHoliday[]> {
    return this.apiClient.get<PublicHoliday[]>('/hr/public-holidays', {
      facilityId: facilityId ?? undefined,
      dateFrom: dateFrom ?? undefined,
      dateTo: dateTo ?? undefined,
      includeInactive,
    });
  }

  create(request: CreatePublicHolidayRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/public-holidays', request, idempotencyKey);
  }

  update(request: UpdatePublicHolidayRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/public-holidays/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/public-holidays/${id}/active`, { isActive });
  }
}
