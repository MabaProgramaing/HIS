import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ComplianceException, CreateComplianceExceptionRequest } from './compliance-exception.models';

@Injectable({ providedIn: 'root' })
export class ComplianceExceptionService {
  private readonly apiClient = inject(ApiClient);

  list(status: string | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<ComplianceException>> {
    return this.apiClient.get<OffsetPagedResponse<ComplianceException>>('/hr/compliance-exceptions', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  create(request: CreateComplianceExceptionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/compliance-exceptions', request);
  }

  revoke(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/compliance-exceptions/${id}/revoke`, { reason });
  }
}
