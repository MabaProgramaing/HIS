import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BillableService, BillableServiceRequest, PatientBilling, PatientInvoiceResult, ServiceCategory } from './patient-billing.models';

@Injectable({ providedIn: 'root' })
export class PatientBillingService {
  private readonly apiClient = inject(ApiClient);

  services(filter: { search?: string | null; category?: ServiceCategory | null; includeInactive?: boolean } = {}): Observable<BillableService[]> {
    return this.apiClient.get<BillableService[]>('/billing/services', {
      search: filter.search ?? undefined,
      category: filter.category ?? undefined,
      includeInactive: filter.includeInactive ?? undefined,
    });
  }

  createService(request: BillableServiceRequest & { code: string }): Observable<string> {
    return this.apiClient.post<string>('/billing/services', request, crypto.randomUUID());
  }

  updateService(id: string, request: BillableServiceRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/services/${id}`, request);
  }

  setServiceActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/services/${id}/active`, { isActive });
  }

  patient(patientId: string): Observable<PatientBilling> {
    return this.apiClient.get<PatientBilling>(`/billing/patients/${patientId}`);
  }

  addCharge(patientId: string, billableServiceId: string, quantity: number, encounterId: string | null): Observable<string> {
    return this.apiClient.post<string>(`/billing/patients/${patientId}/charges`, { billableServiceId, quantity, encounterId }, crypto.randomUUID());
  }

  voidCharge(id: string, reasonItemId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/charges/${id}/void`, { reasonItemId });
  }

  invoice(patientId: string, chargeIds: string[], post: boolean): Observable<PatientInvoiceResult> {
    return this.apiClient.post<PatientInvoiceResult>(`/billing/patients/${patientId}/invoices`, { chargeIds, post }, crypto.randomUUID());
  }

  pay(patientId: string, salesInvoiceId: string, amount: number, cashAccountId: string, reference: string | null): Observable<string> {
    return this.apiClient.post<string>(
      `/billing/patients/${patientId}/payments`,
      { salesInvoiceId, amount, cashAccountId, reference },
      crypto.randomUUID(),
    );
  }
}
