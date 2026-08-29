import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ColdChainStatus,
  ExcursionStatus,
  RecordReadingRequest,
  ReviewExcursionRequest,
  TemperatureExcursion,
  TemperatureReading,
} from './cold-chain.models';

@Injectable({ providedIn: 'root' })
export class ColdChainService {
  private readonly apiClient = inject(ApiClient);

  /** Where every monitored location stands right now, unread ones included and flagged. */
  getStatus(warehouseId: string | null): Observable<ColdChainStatus[]> {
    return this.apiClient.get<ColdChainStatus[]>('/inventory/cold-chain/status', {
      warehouseId: warehouseId ?? undefined,
    });
  }

  listReadings(
    warehouseId: string | null,
    locationId: string | null,
    excursionsOnly = false,
    limit = 100,
  ): Observable<TemperatureReading[]> {
    return this.apiClient.get<TemperatureReading[]>('/inventory/cold-chain/readings', {
      warehouseId: warehouseId ?? undefined,
      locationId: locationId ?? undefined,
      excursionsOnly,
      limit,
    });
  }

  recordReading(request: RecordReadingRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>('/inventory/cold-chain/readings', request, idempotencyKey);
  }

  listExcursions(
    warehouseId: string | null,
    status: ExcursionStatus | null,
    unreviewedOnly = false,
  ): Observable<TemperatureExcursion[]> {
    return this.apiClient.get<TemperatureExcursion[]>('/inventory/cold-chain/excursions', {
      warehouseId: warehouseId ?? undefined,
      status: status ?? undefined,
      unreviewedOnly,
    });
  }

  reviewExcursion(id: string, request: ReviewExcursionRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/cold-chain/excursions/${id}/review`, request, idempotencyKey);
  }
}
