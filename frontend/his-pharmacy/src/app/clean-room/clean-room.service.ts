import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CleanRoomWorkArea,
  EnvironmentalExcursion,
  EnvironmentalReading,
  EnvironmentalReadingOutcome,
  ExcursionDecisionRequest,
  RecordReadingRequest,
} from './clean-room.models';

/**
 * Environmental monitoring for the IV room (spec §34; HIS-112): the work areas, what the gauges said
 * in them, and the excursions a breach raises over the batches compounded while the room was out of
 * specification.
 */
@Injectable({ providedIn: 'root' })
export class CleanRoomService {
  private readonly apiClient = inject(ApiClient);

  workAreas(options: { pharmacyLocationId?: string | null; includeInactive?: boolean } = {}): Observable<CleanRoomWorkArea[]> {
    return this.apiClient.get<CleanRoomWorkArea[]>('/pharmacy/clean-room/work-areas', {
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      includeInactive: options.includeInactive ?? undefined,
    });
  }

  readings(options: { workAreaId?: string | null; limit?: number } = {}): Observable<EnvironmentalReading[]> {
    return this.apiClient.get<EnvironmentalReading[]>('/pharmacy/clean-room/readings', {
      workAreaId: options.workAreaId ?? undefined,
      limit: options.limit ?? undefined,
    });
  }

  recordReading(request: RecordReadingRequest): Observable<EnvironmentalReadingOutcome> {
    return this.apiClient.post<EnvironmentalReadingOutcome>('/pharmacy/clean-room/readings', request);
  }

  excursions(options: { pendingOnly?: boolean; workAreaId?: string | null } = {}): Observable<EnvironmentalExcursion[]> {
    return this.apiClient.get<EnvironmentalExcursion[]>('/pharmacy/clean-room/excursions', {
      pendingOnly: options.pendingOnly ?? undefined,
      workAreaId: options.workAreaId ?? undefined,
    });
  }

  decide(excursionId: string, request: ExcursionDecisionRequest): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/clean-room/excursions/${excursionId}/decision`, request);
  }
}
