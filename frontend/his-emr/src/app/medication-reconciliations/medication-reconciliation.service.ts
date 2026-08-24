import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { MedicationReconciliation, PerformMedicationReconciliationRequest } from './medication-reconciliation.models';

@Injectable({ providedIn: 'root' })
export class MedicationReconciliationService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string): Observable<MedicationReconciliation[]> {
    return this.apiClient.get<MedicationReconciliation[]>(`/emr/medication-reconciliations/patient/${patientId}`);
  }

  perform(request: PerformMedicationReconciliationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/medication-reconciliations', request, crypto.randomUUID());
  }
}
