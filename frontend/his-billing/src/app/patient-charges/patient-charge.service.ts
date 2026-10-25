import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PatientChargeFilter, PatientChargeListItem, PatientChargePolicy } from './patient-charge.models';

@Injectable({ providedIn: 'root' })
export class PatientChargeService {
  private readonly apiClient = inject(ApiClient);

  list(filter: PatientChargeFilter): Observable<PatientChargeListItem[]> {
    return this.apiClient.get<PatientChargeListItem[]>('/billing/charges', {
      status: filter.status ?? undefined,
      category: filter.category ?? undefined,
      creditDueOnly: filter.creditDueOnly || undefined,
    });
  }

  creditReturns(salesInvoiceId: string, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>(`/billing/invoices/${salesInvoiceId}/credit-returns`, {}, idempotencyKey);
  }

  getPolicy(): Observable<PatientChargePolicy> {
    return this.apiClient.get<PatientChargePolicy>('/billing/charge-policy');
  }

  setPolicy(policy: PatientChargePolicy): Observable<void> {
    return this.apiClient.put<void>('/billing/charge-policy', policy);
  }
}
