import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateNumberingSequenceRequest, NumberingSequence } from './numbering-sequence.models';

@Injectable({ providedIn: 'root' })
export class NumberingSequenceService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, includeInactive: boolean): Observable<NumberingSequence[]> {
    return this.apiClient.get<NumberingSequence[]>('/hr/numbering-sequences', {
      facilityId: facilityId ?? undefined,
      includeInactive,
    });
  }

  create(request: CreateNumberingSequenceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/numbering-sequences', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/numbering-sequences/${id}/active`, { isActive });
  }
}
