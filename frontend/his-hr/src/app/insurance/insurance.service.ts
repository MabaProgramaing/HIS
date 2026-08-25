import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateInsuranceEnrollmentRequest,
  CreateInsurancePlanRequest,
  CreateInsuranceProviderRequest,
  InsuranceEnrollment,
  InsurancePlan,
  InsuranceProvider,
  UpdateInsurancePlanRequest,
  UpdateInsuranceProviderRequest,
} from './insurance.models';

@Injectable({ providedIn: 'root' })
export class InsuranceService {
  private readonly apiClient = inject(ApiClient);

  listProviders(isActive: boolean | null): Observable<InsuranceProvider[]> {
    return this.apiClient.get<InsuranceProvider[]>('/hr/insurance-providers', { isActive: isActive ?? undefined });
  }

  createProvider(request: CreateInsuranceProviderRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/insurance-providers', request, idempotencyKey);
  }

  updateProvider(id: string, request: UpdateInsuranceProviderRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-providers/${id}`, request);
  }

  setProviderActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-providers/${id}/active`, { isActive });
  }

  listPlans(insuranceProviderId: string | null, coverageType: number | null, isActive: boolean | null): Observable<InsurancePlan[]> {
    return this.apiClient.get<InsurancePlan[]>('/hr/insurance-plans', {
      insuranceProviderId: insuranceProviderId ?? undefined,
      coverageType: coverageType ?? undefined,
      isActive: isActive ?? undefined,
    });
  }

  createPlan(request: CreateInsurancePlanRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/insurance-plans', request, idempotencyKey);
  }

  updatePlan(id: string, request: UpdateInsurancePlanRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-plans/${id}`, request);
  }

  setPlanActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-plans/${id}/active`, { isActive });
  }

  listEnrollments(employeeId: string | null, status: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<InsuranceEnrollment>> {
    return this.apiClient.get<OffsetPagedResponse<InsuranceEnrollment>>('/hr/insurance-enrollments', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  createEnrollment(request: CreateInsuranceEnrollmentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/insurance-enrollments', request, idempotencyKey);
  }

  approveEnrollment(id: string, approverId: string, cardNumber: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-enrollments/${id}/approve`, { approverId, cardNumber });
  }

  rejectEnrollment(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-enrollments/${id}/reject`, { reason });
  }

  terminateEnrollment(id: string, endDate: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/insurance-enrollments/${id}/terminate`, { endDate, reason });
  }
}
