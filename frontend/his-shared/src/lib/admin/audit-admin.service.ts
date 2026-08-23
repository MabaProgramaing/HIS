import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { OffsetPagedResponse } from '../models/offset-paged-response.model';
import type { AuditEvent } from './admin.models';

export interface AuditEventFilter {
  eventType?: string;
  actorUserId?: string;
  subjectUserId?: string;
}

@Injectable({ providedIn: 'root' })
export class AuditAdminService {
  private readonly apiClient = inject(ApiClient);

  list(pageNumber: number, pageSize: number, filter?: AuditEventFilter): Observable<OffsetPagedResponse<AuditEvent>> {
    return this.apiClient.get<OffsetPagedResponse<AuditEvent>>('/audit-events', { pageNumber, pageSize, ...filter });
  }
}
