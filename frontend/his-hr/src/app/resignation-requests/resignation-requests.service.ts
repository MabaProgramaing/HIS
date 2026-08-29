import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ResignationRequest } from './resignation-requests.models';

@Injectable({ providedIn: 'root' })
export class ResignationRequestsService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: number | null): Observable<ResignationRequest[]> {
    return this.apiClient.get<ResignationRequest[]>('/hr/resignation-requests', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
    });
  }

  acknowledge(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/resignation-requests/${id}/acknowledge`, { comments });
  }

  reject(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/resignation-requests/${id}/reject`, { comments });
  }

  process(id: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/resignation-requests/${id}/process`, {});
  }
}
