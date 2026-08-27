import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { MedicationOrder, MedicationOrderStatus, PrescribeMedicationRequest } from './medication-order.models';

@Injectable({ providedIn: 'root' })
export class MedicationOrderService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20, status?: MedicationOrderStatus): Observable<PaginatedResponse<MedicationOrder>> {
    return this.apiClient.get<PaginatedResponse<MedicationOrder>>(`/emr/medications/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      status,
    });
  }

  prescribe(request: PrescribeMedicationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/medications', request, crypto.randomUUID());
  }

  advanceStatus(id: string, targetStatus: MedicationOrderStatus): Observable<void> {
    return this.apiClient.put<void>(`/emr/medications/${id}/status`, { targetStatus });
  }

  discontinue(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/medications/${id}/discontinue`, { reason, reasonItemId });
  }
}
