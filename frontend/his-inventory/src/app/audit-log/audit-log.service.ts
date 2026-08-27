import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AuditLogEntry, AuditLogFilters } from './audit-log.models';

@Injectable({ providedIn: 'root' })
export class AuditLogService {
  private readonly apiClient = inject(ApiClient);

  list(filters: AuditLogFilters, afterId: string | null = null, pageSize = 20): Observable<PaginatedResponse<AuditLogEntry>> {
    return this.apiClient.get<PaginatedResponse<AuditLogEntry>>('/audit-log', {
      fromDate: filters.fromDate ?? undefined,
      toDate: filters.toDate ?? undefined,
      userId: filters.userId ?? undefined,
      entityName: filters.entityName ?? undefined,
      action: filters.action ?? undefined,
      afterId: afterId ?? undefined,
      pageSize,
    });
  }
}
