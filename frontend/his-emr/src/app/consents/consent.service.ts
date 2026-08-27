import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type ConsentGivenBy = 'Patient' | 'Guardian';

export interface PatientConsent {
  id: string;
  patientId: string;
  encounterId: string | null;
  consentTypeItemId: string | null;
  consentTypeName: string;
  givenBy: ConsentGivenBy;
  guardianName: string | null;
  consentedAt: string;
  version: number;
  providerId: string;
  witnessName: string | null;
  signatureReference: string | null;
  status: 'Active' | 'Withdrawn';
  withdrawnAt: string | null;
  notes: string | null;
}

@Injectable({ providedIn: 'root' })
export class ConsentService {
  private readonly apiClient = inject(ApiClient);

  capture(request: {
    patientId: string;
    consentTypeName: string | null;
    givenBy: ConsentGivenBy;
    consentTypeItemId?: string | null;
    encounterId?: string | null;
    guardianName?: string | null;
    version?: number;
    witnessName?: string | null;
    signatureReference?: string | null;
    notes?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/consents', request, crypto.randomUUID());
  }

  withdraw(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/consents/${id}/withdraw`, {});
  }

  listForPatient(patientId: string): Observable<PatientConsent[]> {
    return this.apiClient.get<PatientConsent[]>(`/emr/consents/patient/${patientId}`);
  }
}
