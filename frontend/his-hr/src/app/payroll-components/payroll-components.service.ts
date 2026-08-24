import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePayrollComponentRequest, PayrollComponent } from './payroll-components.models';

@Injectable({ providedIn: 'root' })
export class PayrollComponentService {
  private readonly apiClient = inject(ApiClient);

  list(componentType: number | null, includeInactive: boolean): Observable<PayrollComponent[]> {
    return this.apiClient.get<PayrollComponent[]>('/hr/payroll-components', { componentType: componentType ?? undefined, includeInactive });
  }

  create(request: CreatePayrollComponentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/payroll-components', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-components/${id}/active`, { isActive });
  }
}
