import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { MedicationConcept, MedicationConceptLookup, SaveMedicationConceptRequest } from './medication.models';

@Injectable({ providedIn: 'root' })
export class MedicationService {
  private readonly apiClient = inject(ApiClient);

  search(
    search: string | null = null,
    options: { includeInactive?: boolean; isControlled?: boolean; therapeuticClassItemId?: string; limit?: number } = {},
  ): Observable<MedicationConceptLookup[]> {
    return this.apiClient.get<MedicationConceptLookup[]>('/pharmacy/medications', {
      search: search ?? undefined,
      includeInactive: options.includeInactive ?? false,
      isControlled: options.isControlled ?? undefined,
      therapeuticClassItemId: options.therapeuticClassItemId ?? undefined,
      limit: options.limit ?? 50,
    });
  }

  get(id: string): Observable<MedicationConcept> {
    return this.apiClient.get<MedicationConcept>(`/pharmacy/medications/${id}`);
  }

  create(request: SaveMedicationConceptRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/medications', request, idempotencyKey);
  }

  update(id: string, request: SaveMedicationConceptRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>(`/pharmacy/medications/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/medications/${id}/active`, { isActive });
  }
}
