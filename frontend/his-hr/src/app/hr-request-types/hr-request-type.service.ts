import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateHrRequestTypeRequest, HrRequestType } from './hr-request-type.models';

@Injectable({ providedIn: 'root' })
export class HrRequestTypeService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive: boolean): Observable<HrRequestType[]> {
    return this.apiClient.get<HrRequestType[]>('/hr/request-types', { includeInactive });
  }

  create(request: CreateHrRequestTypeRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/request-types', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/request-types/${id}/active`, { isActive });
  }
}
