import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateCycleCountRequest,
  CycleCount,
  CycleCountStatus,
  CycleCountSummary,
  RecordCycleCountLineInput,
  RfidSeedResult,
  SeedCycleCountFromRfidReadsRequest,
} from './cycle-count.models';

@Injectable({ providedIn: 'root' })
export class CycleCountService {
  private readonly apiClient = inject(ApiClient);

  list(
    warehouseId: string | null,
    status: CycleCountStatus | null,
    afterId: string | null,
    search: string | null = null,
  ): Observable<PaginatedResponse<CycleCountSummary>> {
    return this.apiClient.get<PaginatedResponse<CycleCountSummary>>('/inventory/cycle-counts', {
      warehouseId: warehouseId ?? undefined,
      status: status ?? undefined,
      afterId: afterId ?? undefined,
      search: search ?? undefined,
    });
  }

  getById(id: string): Observable<CycleCount> {
    return this.apiClient.get<CycleCount>(`/inventory/cycle-counts/${id}`);
  }

  create(request: CreateCycleCountRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/cycle-counts', request, idempotencyKey);
  }

  start(id: string, resnapshotExpectedQuantities = false): Observable<void> {
    return this.apiClient.post<void>(`/inventory/cycle-counts/${id}/start`, { resnapshotExpectedQuantities });
  }

  recordLines(id: string, lines: RecordCycleCountLineInput[]): Observable<void> {
    return this.apiClient.put<void>(`/inventory/cycle-counts/${id}/lines`, { lines });
  }

  complete(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/cycle-counts/${id}/complete`, {}, idempotencyKey);
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/cycle-counts/${id}/cancel`, {});
  }

  seedFromRfidReads(id: string, request: SeedCycleCountFromRfidReadsRequest): Observable<RfidSeedResult> {
    return this.apiClient.post<RfidSeedResult>(`/inventory/cycle-counts/${id}/seed-from-rfid`, request);
  }
}
