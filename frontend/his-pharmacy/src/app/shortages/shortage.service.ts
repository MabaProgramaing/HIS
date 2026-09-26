import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  DeclareShortageRequest,
  MedicationShortage,
  ProjectedShortage,
  ShortageBoardRow,
  UpdateShortageRequest,
} from './shortage.models';

@Injectable({ providedIn: 'root' })
export class ShortageService {
  private readonly apiClient = inject(ApiClient);

  list(options: { activeOnly?: boolean; pharmacyLocationId?: string } = {}): Observable<MedicationShortage[]> {
    return this.apiClient.get<MedicationShortage[]>('/pharmacy/shortages', {
      activeOnly: options.activeOnly ?? true,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      limit: 200,
    });
  }

  board(pharmacyLocationId: string | null = null): Observable<ShortageBoardRow[]> {
    return this.apiClient.get<ShortageBoardRow[]>('/pharmacy/shortages/board', {
      pharmacyLocationId: pharmacyLocationId ?? undefined,
    });
  }

  declare(request: DeclareShortageRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/shortages', request, idempotencyKey);
  }

  update(id: string, request: UpdateShortageRequest): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/shortages/${id}`, request);
  }

  resolve(id: string, endDate: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/shortages/${id}/resolve`, { endDate });
  }

  /**
   * `GET /pharmacy/shortages/projection` — what will bite and when: on-hand and what is still coming,
   * against open demand and the measured rate of use, sorted by time-to-shortage.
   *
   * <b>`pharmacyLocationId` is required here, unlike the board.</b> A projection is a reading of one
   * store's shelves against one store's demand; there is no meaningful "all locations" answer, and the
   * endpoint's signature says so by taking a non-nullable id.
   */
  projection(pharmacyLocationId: string, horizonDays = 0): Observable<ProjectedShortage> {
    return this.apiClient.get<ProjectedShortage>('/pharmacy/shortages/projection', {
      pharmacyLocationId,
      horizonDays,
    });
  }
}
