import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateSalaryBandRequest,
  CreateSalaryStepRequest,
  EmployeeCompensationSummary,
  SalaryBand,
  SalaryStep,
} from './salary-structures.models';

@Injectable({ providedIn: 'root' })
export class SalaryStructuresService {
  private readonly apiClient = inject(ApiClient);

  listBands(
    jobGradeId: string | null,
    facilityId: string | null,
    isActive: boolean | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<SalaryBand>> {
    return this.apiClient.get<OffsetPagedResponse<SalaryBand>>('/hr/salary-structures/bands', {
      jobGradeId: jobGradeId ?? undefined,
      facilityId: facilityId ?? undefined,
      isActive: isActive ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  createBand(request: CreateSalaryBandRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/salary-structures/bands', request, idempotencyKey);
  }

  updateBand(id: string, minSalary: number, midSalary: number, maxSalary: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/salary-structures/bands/${id}`, { minSalary, midSalary, maxSalary });
  }

  setBandActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/salary-structures/bands/${id}/active`, { isActive });
  }

  listSteps(bandId: string): Observable<SalaryStep[]> {
    return this.apiClient.get<SalaryStep[]>(`/hr/salary-structures/bands/${bandId}/steps`);
  }

  createStep(request: CreateSalaryStepRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/salary-structures/steps', request, idempotencyKey);
  }

  updateStepAmount(id: string, amount: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/salary-structures/steps/${id}/amount`, { amount });
  }

  setStepActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/salary-structures/steps/${id}/active`, { isActive });
  }

  getEmployeeSummary(employeeId: string): Observable<EmployeeCompensationSummary> {
    return this.apiClient.get<EmployeeCompensationSummary>(`/hr/salary-structures/employees/${employeeId}/summary`);
  }

  advanceStep(employeeId: string, newContractNumber: string): Observable<string> {
    return this.apiClient.post<string>(
      `/hr/salary-structures/employees/${employeeId}/advance-step`,
      { newContractNumber },
      crypto.randomUUID(),
    );
  }
}
