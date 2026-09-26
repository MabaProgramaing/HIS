import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  DeviationRequest,
  OncologyDoseBandCheck,
  OncologyProtocol,
  PlacementRequest,
  SaveOncologyProtocolRequest,
  SaveOncologyProtocolVersionRequest,
} from './oncology.models';

/**
 * The approved chemotherapy regimen library and the dose bands an order is judged against
 * (spec §35; HIS-113).
 */
@Injectable({ providedIn: 'root' })
export class OncologyProtocolService {
  private readonly apiClient = inject(ApiClient);

  protocols(
    options: { includeInactive?: boolean; publishedVersionsOnly?: boolean; search?: string | null } = {},
  ): Observable<OncologyProtocol[]> {
    return this.apiClient.get<OncologyProtocol[]>('/pharmacy/oncology-protocols', {
      includeInactive: options.includeInactive ?? undefined,
      publishedVersionsOnly: options.publishedVersionsOnly ?? undefined,
      search: options.search ?? undefined,
      limit: 200,
    });
  }

  saveProtocol(request: SaveOncologyProtocolRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/oncology-protocols', request);
  }

  saveVersion(protocolId: string, request: SaveOncologyProtocolVersionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/oncology-protocols/${protocolId}/versions`, request);
  }

  publishVersion(versionId: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/oncology-protocols/versions/${versionId}/publish`, {});
  }

  retireVersion(versionId: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/oncology-protocols/versions/${versionId}/retire`, {});
  }

  place(compoundingOrderId: string, request: PlacementRequest): Observable<OncologyDoseBandCheck[]> {
    return this.apiClient.post<OncologyDoseBandCheck[]>(
      `/pharmacy/oncology-protocols/orders/${compoundingOrderId}/placement`,
      request,
    );
  }

  doseChecks(compoundingOrderId: string): Observable<OncologyDoseBandCheck[]> {
    return this.apiClient.get<OncologyDoseBandCheck[]>(`/pharmacy/oncology-protocols/orders/${compoundingOrderId}/dose-checks`);
  }

  recordDeviation(doseCheckId: string, request: DeviationRequest): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/oncology-protocols/dose-checks/${doseCheckId}/deviation`, request);
  }

  secondCheck(doseCheckId: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/oncology-protocols/dose-checks/${doseCheckId}/second-check`, {});
  }
}
