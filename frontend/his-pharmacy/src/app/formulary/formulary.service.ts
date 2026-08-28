import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { FormularyStatus } from '../medications/medication.models';
import {
  FormularyEntry,
  MedicationAlternative,
  RecordFormularyDecisionRequest,
  SaveMedicationAlternativeRequest,
} from './formulary.models';

@Injectable({ providedIn: 'root' })
export class FormularyService {
  private readonly apiClient = inject(ApiClient);

  list(
    options: { search?: string | null; status?: FormularyStatus; requiresApproval?: boolean; asOf?: string } = {},
  ): Observable<FormularyEntry[]> {
    return this.apiClient.get<FormularyEntry[]>('/pharmacy/formulary', {
      search: options.search ?? undefined,
      status: options.status ?? undefined,
      requiresApproval: options.requiresApproval ?? undefined,
      asOf: options.asOf ?? undefined,
      limit: 200,
    });
  }

  history(medicationConceptId: string): Observable<FormularyEntry[]> {
    return this.apiClient.get<FormularyEntry[]>(`/pharmacy/formulary/medication/${medicationConceptId}`);
  }

  recordDecision(request: RecordFormularyDecisionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/formulary/decisions', request, idempotencyKey);
  }

  amend(
    id: string,
    request: { reviewDate: string | null; decisionReference: string | null; rationaleNotes: string | null },
  ): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/formulary/decisions/${id}`, request);
  }

  listAlternatives(medicationConceptId: string, includeInactive = false): Observable<MedicationAlternative[]> {
    return this.apiClient.get<MedicationAlternative[]>(`/pharmacy/alternatives/medication/${medicationConceptId}`, {
      includeInactive,
    });
  }

  createAlternative(request: SaveMedicationAlternativeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/alternatives', request, idempotencyKey);
  }

  setAlternativeActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/alternatives/${id}/active`, { isActive });
  }
}
