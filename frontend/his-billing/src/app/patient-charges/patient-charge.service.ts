import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreditReturnsRequest, InvoicePatientChargesRequest, PatientCharge, PatientChargePolicy, PatientChargeStatus } from './patient-charge.models';

@Injectable({ providedIn: 'root' })
export class PatientChargeService {
  private readonly apiClient = inject(ApiClient);

  list(filter: { patientId?: string | null; encounterId?: string | null; status?: PatientChargeStatus | null }): Observable<PatientCharge[]> {
    return this.apiClient.get<PatientCharge[]>('/billing/patient-charges', {
      patientId: filter.patientId || undefined,
      encounterId: filter.encounterId || undefined,
      status: filter.status || undefined,
    });
  }

  invoice(request: InvoicePatientChargesRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/patient-charges/invoice', request, idempotencyKey);
  }

  creditReturns(request: CreditReturnsRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/patient-charges/credit-returns', request, idempotencyKey);
  }

  getPolicy(): Observable<PatientChargePolicy> {
    return this.apiClient.get<PatientChargePolicy>('/billing/patient-charges/policy');
  }

  setPolicy(policy: PatientChargePolicy): Observable<void> {
    return this.apiClient.put<void>('/billing/patient-charges/policy', policy);
  }
}
