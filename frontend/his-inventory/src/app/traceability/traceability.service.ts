import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PatientConsumption, ReverseConsumptionRequest, TraceChain } from './traceability.models';

export interface ConsumptionFilters {
  patientId?: string | null;
  procedureId?: string | null;
  itemId?: string | null;
  stockLotId?: string | null;
}

@Injectable({ providedIn: 'root' })
export class TraceabilityService {
  private readonly apiClient = inject(ApiClient);

  listConsumption(
    afterId: string | null,
    filters: ConsumptionFilters = {},
  ): Observable<PaginatedResponse<PatientConsumption>> {
    return this.apiClient.get<PaginatedResponse<PatientConsumption>>('/inventory/patient-consumption', {
      afterId: afterId ?? undefined,
      patientId: filters.patientId ?? undefined,
      procedureId: filters.procedureId ?? undefined,
      itemId: filters.itemId ?? undefined,
      stockLotId: filters.stockLotId ?? undefined,
    });
  }

  trace(params: {
    stockLotId?: string;
    lotNumber?: string;
    stockSerialId?: string;
    patientId?: string;
  }): Observable<TraceChain> {
    return this.apiClient.get<TraceChain>('/inventory/patient-consumption/trace', {
      stockLotId: params.stockLotId ?? undefined,
      lotNumber: params.lotNumber ?? undefined,
      stockSerialId: params.stockSerialId ?? undefined,
      patientId: params.patientId ?? undefined,
    });
  }

  reverse(id: string, request: ReverseConsumptionRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/patient-consumption/${id}/reverse`, request, idempotencyKey);
  }
}
