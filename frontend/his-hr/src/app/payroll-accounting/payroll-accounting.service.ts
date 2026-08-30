import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePayrollAccountMappingRequest, PayrollAccountMapping, PayrollJournalEntry, PayrollJournalLine } from './payroll-accounting.models';

@Injectable({ providedIn: 'root' })
export class PayrollAccountingService {
  private readonly apiClient = inject(ApiClient);

  listMappings(includeInactive: boolean): Observable<PayrollAccountMapping[]> {
    return this.apiClient.get<PayrollAccountMapping[]>('/hr/payroll-accounting/mappings', { includeInactive });
  }

  createMapping(request: CreatePayrollAccountMappingRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/payroll-accounting/mappings', request, idempotencyKey);
  }

  setMappingActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-accounting/mappings/${id}/active`, { isActive });
  }

  listJournalEntries(payrollRunId: string | null): Observable<PayrollJournalEntry[]> {
    return this.apiClient.get<PayrollJournalEntry[]>('/hr/payroll-accounting/journal-entries', { payrollRunId: payrollRunId ?? undefined });
  }

  listJournalLines(entryId: string): Observable<PayrollJournalLine[]> {
    return this.apiClient.get<PayrollJournalLine[]>(`/hr/payroll-accounting/journal-entries/${entryId}/lines`);
  }

  generateJournalEntry(payrollRunId: string): Observable<string> {
    return this.apiClient.post<string>('/hr/payroll-accounting/journal-entries', { payrollRunId }, crypto.randomUUID());
  }

  markJournalEntryExported(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-accounting/journal-entries/${id}/mark-exported`, {});
  }
}
