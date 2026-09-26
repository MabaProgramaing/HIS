import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CloseFiscalYearRequest, CreateFiscalPeriodRequest, CreateFiscalYearRequest, FiscalPeriod, FiscalYear } from './fiscal-year.models';

@Injectable({ providedIn: 'root' })
export class FiscalYearService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<FiscalYear[]> {
    return this.apiClient.get<FiscalYear[]>('/billing/fiscal-years');
  }

  create(request: CreateFiscalYearRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/fiscal-years', request, idempotencyKey);
  }

  close(id: string, request: CloseFiscalYearRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${id}/close`, request);
  }

  lock(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${id}/lock`, {});
  }

  reopen(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${id}/reopen`, {});
  }

  listPeriods(fiscalYearId: string): Observable<FiscalPeriod[]> {
    return this.apiClient.get<FiscalPeriod[]>(`/billing/fiscal-years/${fiscalYearId}/periods`);
  }

  createPeriod(fiscalYearId: string, request: CreateFiscalPeriodRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/fiscal-years/${fiscalYearId}/periods`, request, idempotencyKey);
  }

  softClosePeriod(fiscalYearId: string, periodId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${fiscalYearId}/periods/${periodId}/soft-close`, {});
  }

  closePeriod(fiscalYearId: string, periodId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${fiscalYearId}/periods/${periodId}/close`, {});
  }

  lockPeriod(fiscalYearId: string, periodId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${fiscalYearId}/periods/${periodId}/lock`, {});
  }

  reopenPeriod(fiscalYearId: string, periodId: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/fiscal-years/${fiscalYearId}/periods/${periodId}/reopen`, {});
  }
}
