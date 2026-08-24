import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { GeneratePayrollBankBatchRequest, PayrollBankBatch, PayrollBankPaymentLine } from './payroll-bank-payments.models';

@Injectable({ providedIn: 'root' })
export class PayrollBankPaymentService {
  private readonly apiClient = inject(ApiClient);

  listBatches(payrollRunId: string | null): Observable<PayrollBankBatch[]> {
    return this.apiClient.get<PayrollBankBatch[]>('/hr/payroll-bank-payments/batches', { payrollRunId: payrollRunId ?? undefined });
  }

  listLines(batchId: string): Observable<PayrollBankPaymentLine[]> {
    return this.apiClient.get<PayrollBankPaymentLine[]>(`/hr/payroll-bank-payments/batches/${batchId}/lines`);
  }

  generateBatch(request: GeneratePayrollBankBatchRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/payroll-bank-payments/batches', request, idempotencyKey);
  }

  submitBatch(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-bank-payments/batches/${id}/submit`, {});
  }

  reconcileBatch(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-bank-payments/batches/${id}/reconcile`, {});
  }

  markLinePaid(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-bank-payments/lines/${id}/paid`, {});
  }

  rejectLine(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-bank-payments/lines/${id}/reject`, { reason });
  }
}
