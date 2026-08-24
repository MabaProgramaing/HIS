import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddManualPayslipLineRequest, Payslip, PayslipLine } from './payslips.models';

@Injectable({ providedIn: 'root' })
export class PayslipService {
  private readonly apiClient = inject(ApiClient);

  list(payrollRunId: string | null, employeeId: string | null): Observable<Payslip[]> {
    return this.apiClient.get<Payslip[]>('/hr/payslips', { payrollRunId: payrollRunId ?? undefined, employeeId: employeeId ?? undefined });
  }

  getById(id: string): Observable<Payslip> {
    return this.apiClient.get<Payslip>(`/hr/payslips/${id}`);
  }

  listLines(id: string): Observable<PayslipLine[]> {
    return this.apiClient.get<PayslipLine[]>(`/hr/payslips/${id}/lines`);
  }

  addLine(id: string, request: AddManualPayslipLineRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/hr/payslips/${id}/lines`, request, idempotencyKey);
  }

  voidPayslip(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payslips/${id}/void`, { reason });
  }
}
