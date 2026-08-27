import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type ProcedureOutcome = 'Successful' | 'PartiallySuccessful' | 'Aborted' | 'Complicated';

export interface ProcedureRecord {
  id: string;
  patientId: string;
  encounterId: string | null;
  clinicalOrderId: string | null;
  procedureDefinitionId: string | null;
  procedureName: string;
  indicationDiagnosisId: string | null;
  indication: string | null;
  performedAt: string;
  location: string | null;
  providerId: string;
  assistants: string | null;
  findings: string | null;
  complications: string | null;
  outcome: string | null;
  materialsUsed: string | null;
  notes: string | null;
}

export const PROCEDURE_OUTCOME_OPTIONS: ProcedureOutcome[] = [
  'Successful', 'PartiallySuccessful', 'Aborted', 'Complicated',
];

@Injectable({ providedIn: 'root' })
export class ProcedureService {
  private readonly apiClient = inject(ApiClient);

  record(request: {
    patientId: string;
    procedureName: string | null;
    performedAt: string;
    procedureDefinitionId?: string | null;
    encounterId?: string | null;
    indicationDiagnosisId?: string | null;
    indication?: string | null;
    location?: string | null;
    assistants?: string | null;
    findings?: string | null;
    complications?: string | null;
    outcome?: ProcedureOutcome | null;
    materialsUsed?: string | null;
    notes?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/procedures', request, crypto.randomUUID());
  }

  listForPatient(patientId: string): Observable<ProcedureRecord[]> {
    return this.apiClient.get<ProcedureRecord[]>(`/emr/procedures/patient/${patientId}`);
  }
}
