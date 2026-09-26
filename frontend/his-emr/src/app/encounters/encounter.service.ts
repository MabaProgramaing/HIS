import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { OpenEncounterBoardItem, Encounter, EncounterDispositionType, OpenEncounterRequest } from './encounter.models';

@Injectable({ providedIn: 'root' })
export class EncounterService {
  private readonly apiClient = inject(ApiClient);

  getOpenBoard(departmentItemId: string | null = null): Observable<OpenEncounterBoardItem[]> {
    return this.apiClient.get<OpenEncounterBoardItem[]>('/emr/encounters/open-board', {
      departmentItemId: departmentItemId ?? undefined,
    });
  }

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<Encounter>> {
    return this.apiClient.get<PaginatedResponse<Encounter>>(`/emr/encounters/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  getById(id: string): Observable<Encounter> {
    return this.apiClient.get<Encounter>(`/emr/encounters/${id}`);
  }

  open(request: OpenEncounterRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/encounters', request, crypto.randomUUID());
  }

  complete(id: string, disposition: EncounterDispositionType | null = null, dispositionNotes: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/encounters/${id}/complete`, { disposition, dispositionNotes });
  }

  cancel(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/encounters/${id}/cancel`, { reason });
  }

  transfer(id: string, department: string | null, location: string | null, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/encounters/${id}/transfer`, { department, location, reason });
  }
}
