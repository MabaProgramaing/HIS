import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { IntegrationMessageLog } from './integration-hub.models';

@Injectable({ providedIn: 'root' })
export class IntegrationHubService {
  private readonly apiClient = inject(ApiClient);

  list(
    eventType: string | null,
    status: string | null,
    correlationId: string | null,
    fromDate: string | null,
    toDate: string | null,
    pageNumber = 1,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<IntegrationMessageLog>> {
    return this.apiClient.get<OffsetPagedResponse<IntegrationMessageLog>>('/hr/integration-hub/messages', {
      eventType: eventType ?? undefined,
      status: status ?? undefined,
      correlationId: correlationId ?? undefined,
      fromDate: fromDate ?? undefined,
      toDate: toDate ?? undefined,
      pageNumber,
      pageSize,
    });
  }
}
